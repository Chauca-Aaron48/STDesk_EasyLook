using System.Collections.Concurrent;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading.Channels;
using STDesk.Integrations.Discord.Ports;

namespace STDesk.Integrations.Discord.Rpc;

/// <summary>Un evento que Discord envía por su cuenta (p. ej. "alguien empezó a hablar").</summary>
/// <param name="Name">Nombre del evento ("SPEAKING_START", "VOICE_STATE_UPDATE"...).</param>
/// <param name="Data">Datos del evento.</param>
internal sealed record RpcEvent(string Name, JsonElement Data);

/// <summary>Discord respondió a un comando con un error, o cerró la conexión con un motivo.</summary>
public sealed class DiscordRpcException(int code, string message) : Exception(message)
{
    /// <summary>Código de error de Discord (p. ej. 4006 = token no válido, 5000 = autorización rechazada).</summary>
    public int Code { get; } = code;
}

/// <summary>
/// Cliente del protocolo RPC de la app de escritorio de Discord.
/// </summary>
/// <remarks>
/// Cada comando lleva un "nonce" (un id aleatorio) y Discord lo repite en su respuesta: así se
/// sabe a qué comando responde cada mensaje aunque lleguen mezclados con eventos. Un único
/// bucle lee todo lo que llega y lo reparte: las respuestas a quien espera su comando, los
/// eventos a <see cref="Events"/>.
/// </remarks>
internal sealed class DiscordRpcClient : IAsyncDisposable
{
    /// <summary>Tiempo máximo para la respuesta a un comando normal.</summary>
    public static readonly TimeSpan DefaultTimeout = TimeSpan.FromSeconds(10);

    private readonly IDiscordIpcConnection _connection;
    private readonly ConcurrentDictionary<string, TaskCompletionSource<JsonElement>> _pending = new();
    private readonly Channel<RpcEvent> _events = Channel.CreateUnbounded<RpcEvent>();
    private readonly SemaphoreSlim _sendLock = new(1, 1);
    private readonly CancellationTokenSource _stop = new();
    private Task? _readLoop;

    public DiscordRpcClient(IDiscordIpcConnection connection) => _connection = connection;

    /// <summary>
    /// Eventos de Discord en orden de llegada. La secuencia termina con una excepción si se
    /// pierde la conexión.
    /// </summary>
    public ChannelReader<RpcEvent> Events => _events.Reader;

    /// <summary>
    /// Saluda a Discord con el Client ID y espera su "READY". Devuelve los datos del usuario
    /// que tiene Discord abierto. Después empieza a leer en segundo plano.
    /// </summary>
    public async Task<JsonElement> HandshakeAsync(string clientId, CancellationToken cancellationToken)
    {
        var handshake = new JsonObject { ["v"] = 1, ["client_id"] = clientId };
        await SendFrameAsync(DiscordOpcode.Handshake, handshake, cancellationToken);

        while (true)
        {
            DiscordFrame frame = await _connection.ReceiveAsync(cancellationToken);
            if (frame.Opcode == DiscordOpcode.Close)
            {
                throw ReadCloseReason(frame);
            }

            if (frame.Opcode != DiscordOpcode.Frame)
            {
                continue;
            }

            using JsonDocument document = JsonDocument.Parse(frame.Json);
            JsonElement root = document.RootElement;
            if (ReadString(root, "evt") == "READY")
            {
                JsonElement user = root.TryGetProperty("data", out JsonElement data) &&
                    data.TryGetProperty("user", out JsonElement readyUser)
                        ? readyUser.Clone()
                        : default;
                _readLoop = Task.Run(ReadLoopAsync, CancellationToken.None);
                return user;
            }
        }
    }

    /// <summary>
    /// Envía un comando y espera su respuesta. Lanza <see cref="DiscordRpcException"/> si
    /// Discord responde con un error.
    /// </summary>
    /// <param name="command">Nombre del comando ("GET_VOICE_SETTINGS", "SUBSCRIBE"...).</param>
    /// <param name="args">Argumentos; null = sin argumentos.</param>
    /// <param name="cancellationToken">Cancela la espera de la respuesta.</param>
    /// <param name="eventName">Solo para SUBSCRIBE/UNSUBSCRIBE: el evento.</param>
    /// <param name="timeout">null = esperar sin límite (AUTHORIZE espera a que el usuario acepte).</param>
    public async Task<JsonElement> SendCommandAsync(
        string command,
        JsonObject? args,
        CancellationToken cancellationToken,
        string? eventName = null,
        TimeSpan? timeout = null)
    {
        string nonce = Guid.NewGuid().ToString("N");
        var completion = new TaskCompletionSource<JsonElement>(TaskCreationOptions.RunContinuationsAsynchronously);
        _pending[nonce] = completion;

        try
        {
            var message = new JsonObject
            {
                ["cmd"] = command,
                ["args"] = args ?? [],
                ["nonce"] = nonce,
            };
            if (eventName is not null)
            {
                message["evt"] = eventName;
            }

            await SendFrameAsync(DiscordOpcode.Frame, message, cancellationToken);

            Task<JsonElement> response = completion.Task;
            return timeout is { } limit
                ? await response.WaitAsync(limit, cancellationToken)
                : await response.WaitAsync(cancellationToken);
        }
        finally
        {
            _pending.TryRemove(nonce, out _);
        }
    }

    /// <summary>Suscribe a un evento de Discord. <paramref name="args"/> puede limitarlo a un canal.</summary>
    public Task SubscribeAsync(string eventName, JsonObject? args, CancellationToken cancellationToken) =>
        SendCommandAsync("SUBSCRIBE", args, cancellationToken, eventName, DefaultTimeout);

    public Task UnsubscribeAsync(string eventName, JsonObject? args, CancellationToken cancellationToken) =>
        SendCommandAsync("UNSUBSCRIBE", args, cancellationToken, eventName, DefaultTimeout);

    public async ValueTask DisposeAsync()
    {
        await _stop.CancelAsync();
        await _connection.DisposeAsync();
        if (_readLoop is not null)
        {
            try
            {
                await _readLoop;
            }
            catch (Exception exception) when (exception is IOException or OperationCanceledException or ObjectDisposedException)
            {
                // La conexión ya estaba cerrada.
            }
        }

        _sendLock.Dispose();
        _stop.Dispose();
    }

    private async Task ReadLoopAsync()
    {
        Exception? failure = null;
        try
        {
            while (true)
            {
                DiscordFrame frame = await _connection.ReceiveAsync(_stop.Token);
                switch (frame.Opcode)
                {
                    case DiscordOpcode.Frame:
                        Dispatch(frame.Json);
                        break;

                    case DiscordOpcode.Ping:
                        // Discord comprueba que seguimos vivos: se le devuelve lo mismo.
                        await SendRawAsync(DiscordOpcode.Pong, frame.Json, _stop.Token);
                        break;

                    case DiscordOpcode.Close:
                        throw ReadCloseReason(frame);
                }
            }
        }
        catch (Exception exception)
        {
            failure = exception is DiscordRpcException rpcException
                ? new IOException($"Discord closed the connection: {rpcException.Message}", rpcException)
                : exception;
        }
        finally
        {
            // Quien espera una respuesta o un evento se entera de que la conexión terminó.
            foreach (TaskCompletionSource<JsonElement> pending in _pending.Values)
            {
                pending.TrySetException(failure ?? new IOException("Discord closed the connection."));
            }

            _events.Writer.TryComplete(failure);
        }
    }

    private void Dispatch(ReadOnlyMemory<byte> json)
    {
        using JsonDocument document = JsonDocument.Parse(json);
        JsonElement root = document.RootElement;
        string? command = ReadString(root, "cmd");
        string? eventName = ReadString(root, "evt");
        string? nonce = ReadString(root, "nonce");
        JsonElement data = root.TryGetProperty("data", out JsonElement value) ? value.Clone() : default;

        // Respuesta a un comando nuestro.
        if (nonce is not null && _pending.TryGetValue(nonce, out TaskCompletionSource<JsonElement>? completion))
        {
            if (eventName == "ERROR")
            {
                completion.TrySetException(ReadError(data));
            }
            else
            {
                completion.TrySetResult(data);
            }

            return;
        }

        // Evento al que estamos suscritos.
        if (command == "DISPATCH" && eventName is not null)
        {
            _events.Writer.TryWrite(new RpcEvent(eventName, data));
        }
    }

    private Task SendFrameAsync(DiscordOpcode opcode, JsonObject message, CancellationToken cancellationToken) =>
        SendRawAsync(opcode, JsonSerializer.SerializeToUtf8Bytes(message), cancellationToken);

    private async Task SendRawAsync(DiscordOpcode opcode, ReadOnlyMemory<byte> json, CancellationToken cancellationToken)
    {
        // Dos mensajes no pueden escribirse a la vez en la tubería: se mezclarían sus bytes.
        await _sendLock.WaitAsync(cancellationToken);
        try
        {
            await _connection.SendAsync(opcode, json, cancellationToken);
        }
        finally
        {
            _sendLock.Release();
        }
    }

    private static DiscordRpcException ReadCloseReason(DiscordFrame frame)
    {
        try
        {
            using JsonDocument document = JsonDocument.Parse(frame.Json);
            return ReadError(document.RootElement);
        }
        catch (JsonException)
        {
            return new DiscordRpcException(0, "Discord closed the connection.");
        }
    }

    private static DiscordRpcException ReadError(JsonElement data)
    {
        int code = data.ValueKind == JsonValueKind.Object &&
            data.TryGetProperty("code", out JsonElement codeValue) &&
            codeValue.TryGetInt32(out int number)
                ? number
                : 0;
        string message = (data.ValueKind == JsonValueKind.Object ? ReadString(data, "message") : null) ?? "Unknown Discord error.";
        return new DiscordRpcException(code, message);
    }

    private static string? ReadString(JsonElement element, string property) =>
        element.TryGetProperty(property, out JsonElement value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;
}
