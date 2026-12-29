using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading.Channels;
using STDesk.Core.Assets;
using STDesk.Core.State;
using STDesk.Integrations.Discord.Ports;

namespace STDesk.Integrations.Discord.Tests;

/// <summary>
/// Discord falso al otro lado de la tubería: contesta al saludo con READY y a cada comando con
/// lo que diga <see cref="Responses"/> (o con un error de <see cref="Errors"/>).
/// </summary>
internal sealed class FakeDiscordConnection : IDiscordIpcConnection
{
    private readonly Channel<DiscordFrame> _incoming = Channel.CreateUnbounded<DiscordFrame>();
    private readonly List<JsonObject> _sent = [];

    /// <summary>Usuario que devuelve el READY.</summary>
    public JsonObject ReadyUser { get; set; } = new() { ["id"] = "me", ["username"] = "aaron" };

    /// <summary>Datos de la respuesta a cada comando. Sin entrada = objeto vacío.</summary>
    public Dictionary<string, Func<JsonObject, JsonNode?>> Responses { get; } = [];

    /// <summary>Comandos a los que Discord responde con un error (código y mensaje).</summary>
    public Dictionary<string, (int Code, string Message)> Errors { get; } = [];

    /// <summary>Comandos a los que Discord no responde nunca (p. ej. AUTHORIZE sin aceptar).</summary>
    public HashSet<string> Unanswered { get; } = [];

    public List<ReadOnlyMemory<byte>> Pongs { get; } = [];

    public bool IsDisposed { get; private set; }

    /// <summary>Copia de los comandos recibidos, en orden.</summary>
    public IReadOnlyList<JsonObject> Sent
    {
        get
        {
            lock (_sent)
            {
                return [.. _sent];
            }
        }
    }

    public IEnumerable<JsonObject> SentCommands(string command) =>
        Sent.Where(message => (string?)message["cmd"] == command);

    /// <summary>Discord envía un evento.</summary>
    public void PushEvent(string name, JsonNode data) => Push(new JsonObject
    {
        ["cmd"] = "DISPATCH",
        ["evt"] = name,
        ["data"] = data,
    });

    public void PushFrame(DiscordOpcode opcode, string json) =>
        _incoming.Writer.TryWrite(new DiscordFrame(opcode, System.Text.Encoding.UTF8.GetBytes(json)));

    /// <summary>Discord se cierra.</summary>
    public void Close() => _incoming.Writer.TryComplete();

    public Task SendAsync(DiscordOpcode opcode, ReadOnlyMemory<byte> json, CancellationToken cancellationToken)
    {
        switch (opcode)
        {
            case DiscordOpcode.Handshake:
                Push(new JsonObject
                {
                    ["cmd"] = "DISPATCH",
                    ["evt"] = "READY",
                    ["data"] = new JsonObject { ["v"] = 1, ["user"] = ReadyUser.DeepClone() },
                });
                break;

            case DiscordOpcode.Pong:
                lock (Pongs)
                {
                    Pongs.Add(json.ToArray());
                }

                break;

            case DiscordOpcode.Frame:
                Answer(JsonNode.Parse(json.Span)!.AsObject());
                break;
        }

        return Task.CompletedTask;
    }

    public async Task<DiscordFrame> ReceiveAsync(CancellationToken cancellationToken)
    {
        try
        {
            return await _incoming.Reader.ReadAsync(cancellationToken);
        }
        catch (ChannelClosedException exception)
        {
            throw new IOException("Pipe closed.", exception);
        }
    }

    public ValueTask DisposeAsync()
    {
        IsDisposed = true;
        Close();
        return ValueTask.CompletedTask;
    }

    private void Answer(JsonObject message)
    {
        lock (_sent)
        {
            _sent.Add(message);
        }

        string command = (string)message["cmd"]!;
        if (Unanswered.Contains(command))
        {
            return;
        }

        var response = new JsonObject
        {
            ["cmd"] = command,
            ["nonce"] = (string?)message["nonce"],
        };

        if (Errors.TryGetValue(command, out (int Code, string Message) error))
        {
            response["evt"] = "ERROR";
            response["data"] = new JsonObject { ["code"] = error.Code, ["message"] = error.Message };
        }
        else
        {
            response["evt"] = message["evt"]?.DeepClone();
            response["data"] = Responses.TryGetValue(command, out Func<JsonObject, JsonNode?>? respond)
                ? respond(message)
                : new JsonObject();
        }

        Push(response);
    }

    private void Push(JsonObject message) =>
        _incoming.Writer.TryWrite(new DiscordFrame(DiscordOpcode.Frame, JsonSerializer.SerializeToUtf8Bytes(message)));
}

/// <summary>Da las conexiones en orden; cuando se acaban, Discord está "cerrado".</summary>
internal sealed class FakeDiscordIpc : IDiscordIpc
{
    private readonly Queue<FakeDiscordConnection> _connections = new();

    public int Attempts { get; private set; }

    public void Enqueue(FakeDiscordConnection connection)
    {
        lock (_connections)
        {
            _connections.Enqueue(connection);
        }
    }

    public Task<IDiscordIpcConnection?> ConnectAsync(CancellationToken cancellationToken)
    {
        lock (_connections)
        {
            Attempts++;
            return Task.FromResult<IDiscordIpcConnection?>(_connections.TryDequeue(out FakeDiscordConnection? next) ? next : null);
        }
    }
}

internal sealed class FakeDiscordOAuth : IDiscordOAuth
{
    public static readonly DiscordTokens ExchangedTokens =
        new("new-access", "new-refresh", new DateTimeOffset(2030, 1, 1, 0, 0, 0, TimeSpan.Zero));

    public static readonly DiscordTokens RefreshedTokens =
        new("refreshed-access", "refreshed-refresh", new DateTimeOffset(2030, 1, 1, 0, 0, 0, TimeSpan.Zero));

    public List<string> ExchangedCodes { get; } = [];

    public List<string> RefreshedTokensUsed { get; } = [];

    public bool Fail { get; set; }

    public Task<DiscordTokens> ExchangeCodeAsync(string code, CancellationToken cancellationToken)
    {
        ExchangedCodes.Add(code);
        return Fail ? throw new DiscordOAuthException("invalid_grant") : Task.FromResult(ExchangedTokens);
    }

    public Task<DiscordTokens> RefreshAsync(string refreshToken, CancellationToken cancellationToken)
    {
        RefreshedTokensUsed.Add(refreshToken);
        return Fail ? throw new DiscordOAuthException("invalid_grant") : Task.FromResult(RefreshedTokens);
    }
}

internal sealed class FakeTokenStore : IDiscordTokenStore
{
    public DiscordTokens? Tokens { get; set; }

    public DiscordTokens? Load() => Tokens;

    public void Save(DiscordTokens tokens) => Tokens = tokens;

    public void Clear() => Tokens = null;
}

internal sealed class FakeIconReader : IAppIconReader
{
    public Task<IconImage?> ReadAsync(string app, CancellationToken cancellationToken) =>
        Task.FromResult<IconImage?>(new IconImage(System.Text.Encoding.UTF8.GetBytes("icon-" + app), "image/png"));
}

/// <summary>Descarga falsa: la "foto" es el texto "avatar-{usuario}-{avatar}"; null si <see cref="Fail"/>.</summary>
internal sealed class FakeAvatarDownloader : IDiscordAvatarDownloader
{
    private int _downloads;

    public bool Fail { get; set; }

    public int Downloads => _downloads;

    public Task<IconImage?> DownloadAsync(string userId, string avatarHash, CancellationToken cancellationToken)
    {
        Interlocked.Increment(ref _downloads);
        return Task.FromResult(Fail
            ? null
            : new IconImage(System.Text.Encoding.UTF8.GetBytes($"avatar-{userId}-{avatarHash}"), "image/png"));
    }
}

/// <summary>Almacén falso: el id es el texto de la imagen, para que los tests lo puedan predecir.</summary>
internal sealed class FakeAssetStore : IAssetStore
{
    public string Add(byte[] content, string contentType) => System.Text.Encoding.UTF8.GetString(content);
}

/// <summary>Guarda lo publicado y permite esperar (con límite) a un estado concreto.</summary>
internal sealed class RecordingStatePublisher : IStatePublisher, IDisposable
{
    private static readonly TimeSpan WaitLimit = TimeSpan.FromSeconds(5);

    private readonly List<DiscordVoiceState> _published = [];
    private readonly SemaphoreSlim _changed = new(0);

    public IReadOnlyList<DiscordVoiceState> Published
    {
        get
        {
            lock (_published)
            {
                return [.. _published];
            }
        }
    }

    public void Dispose() => _changed.Dispose();

    public void Publish(string topic, object data)
    {
        Assert.Equal(DiscordIntegration.VoiceTopic, topic);
        lock (_published)
        {
            _published.Add((DiscordVoiceState)data);
        }

        _changed.Release();
    }

    /// <summary>Espera a que se publique un estado que cumpla <paramref name="match"/>.</summary>
    public async Task<DiscordVoiceState> WaitForAsync(Func<DiscordVoiceState, bool> match)
    {
        using var timeout = new CancellationTokenSource(WaitLimit);
        while (true)
        {
            DiscordVoiceState? found = Published.LastOrDefault(match);
            if (found is not null)
            {
                return found;
            }

            try
            {
                await _changed.WaitAsync(timeout.Token);
            }
            catch (OperationCanceledException)
            {
                string seen = string.Join(", ", Published.Select(state => state.Status));
                throw new TimeoutException($"The expected state was not published. Seen: {seen}");
            }
        }
    }

    public Task<DiscordVoiceState> WaitForStatusAsync(string status) =>
        WaitForAsync(state => state.Status == status);
}

/// <summary>Reloj fijo, para probar la caducidad del token.</summary>
internal sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
{
    public override DateTimeOffset GetUtcNow() => now;
}
