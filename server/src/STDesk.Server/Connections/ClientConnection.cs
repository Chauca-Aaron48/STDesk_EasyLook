using System.Buffers;
using System.Net.WebSockets;
using System.Threading.Channels;
using STDesk.Server.Protocol;

namespace STDesk.Server.Connections;

/// <summary>Resultado de leer un mensaje del socket.</summary>
internal enum ReceiveStatus
{
    /// <summary>Llegó un mensaje completo.</summary>
    Message,

    /// <summary>El cliente cerró la conexión.</summary>
    Closed,

    /// <summary>El mensaje superó el tamaño máximo permitido.</summary>
    TooLarge,
}

/// <summary>Mensaje recibido. <see cref="Payload"/> solo tiene datos si el estado es Message.</summary>
internal readonly record struct ReceivedMessage(ReceiveStatus Status, ReadOnlyMemory<byte> Payload);

/// <summary>
/// Un teléfono conectado. Envuelve el WebSocket y resuelve dos problemas del código anterior.
/// </summary>
/// <remarks>
/// 1) ENVÍOS CONCURRENTES. Un WebSocket NO admite dos <c>SendAsync</c> a la vez. Aquí nadie
///    escribe directamente en el socket: los mensajes se meten en una cola (Channel) y un único
///    bucle (<see cref="StartSending"/>) los envía uno a uno. Es el patrón productor/consumidor;
///    en C++ sería una cola protegida por mutex + condition_variable con un hilo consumidor.
///
/// 2) MENSAJES FRAGMENTADOS. Un mensaje WebSocket puede llegar en varios trozos. Se acumulan
///    hasta recibir el último fragmento (EndOfMessage), con un límite de tamaño.
/// </remarks>
internal sealed class ClientConnection
{
    // Si el teléfono no da abasto (Wi-Fi lento), se descartan los mensajes MÁS VIEJOS: en un panel
    // en tiempo real importa el estado más reciente, no el historial completo.
    private const int OutgoingQueueCapacity = 256;
    private const int ReceiveChunkBytes = 4 * 1024;
    private static readonly TimeSpan CloseTimeout = TimeSpan.FromSeconds(2);

    private readonly WebSocket _socket;
    private readonly Channel<byte[]> _outgoing = Channel.CreateBounded<byte[]>(
        new BoundedChannelOptions(OutgoingQueueCapacity)
        {
            FullMode = BoundedChannelFullMode.DropOldest,
            SingleReader = true,
        });

    private Task _sendLoop = Task.CompletedTask;

    public ClientConnection(WebSocket socket, string remoteAddress)
    {
        _socket = socket;
        RemoteAddress = remoteAddress;
    }

    public Guid Id { get; } = Guid.NewGuid();

    public string RemoteAddress { get; }

    /// <summary>Pone en marcha el bucle que vacía la cola de salida hacia el socket.</summary>
    public void StartSending(CancellationToken cancellationToken)
    {
        _sendLoop = RunSendLoopAsync(cancellationToken);
    }

    /// <summary>Encola un mensaje para este cliente. No bloquea.</summary>
    public void Send(ServerMessage message) => Enqueue(ProtocolJson.Serialize(message));

    /// <summary>
    /// Encola bytes ya serializados. Lo usa el broadcast: se serializa UNA vez y se reutilizan
    /// los mismos bytes para todos los clientes.
    /// </summary>
    public void Enqueue(byte[] utf8Json) => _outgoing.Writer.TryWrite(utf8Json);

    /// <summary>Espera el siguiente mensaje completo del cliente.</summary>
    public async Task<ReceivedMessage> ReceiveAsync(int maxMessageBytes, CancellationToken cancellationToken)
    {
        // Buffer que crece según hace falta (como un std::vector<uint8_t> con reserve()).
        var buffer = new ArrayBufferWriter<byte>(ReceiveChunkBytes);

        while (true)
        {
            ValueWebSocketReceiveResult result =
                await _socket.ReceiveAsync(buffer.GetMemory(ReceiveChunkBytes), cancellationToken);

            if (result.MessageType == WebSocketMessageType.Close)
            {
                return new ReceivedMessage(ReceiveStatus.Closed, default);
            }

            buffer.Advance(result.Count);

            if (buffer.WrittenCount > maxMessageBytes)
            {
                return new ReceivedMessage(ReceiveStatus.TooLarge, default);
            }

            if (result.EndOfMessage)
            {
                return new ReceivedMessage(ReceiveStatus.Message, buffer.WrittenMemory);
            }
        }
    }

    /// <summary>Termina de enviar lo pendiente y cierra la conexión de forma ordenada.</summary>
    public async Task CloseAsync(WebSocketCloseStatus status, string description)
    {
        // 1) No se aceptan más mensajes; el bucle de envío vacía lo que queda y termina.
        _outgoing.Writer.TryComplete();

        try
        {
            await _sendLoop.WaitAsync(CloseTimeout);

            // 2) Solo ahora se envía el "close": si se hiciera con el bucle de envío activo,
            //    habría dos envíos simultáneos en el socket.
            if (_socket.State is WebSocketState.Open or WebSocketState.CloseReceived)
            {
                using var timeout = new CancellationTokenSource(CloseTimeout);
                await _socket.CloseOutputAsync(status, description, timeout.Token);
            }
        }
        catch (Exception exception) when (exception is WebSocketException or OperationCanceledException or TimeoutException)
        {
            // El cliente ya no está: no hay nada más que cerrar.
        }
    }

    private async Task RunSendLoopAsync(CancellationToken cancellationToken)
    {
        try
        {
            // "await foreach" recorre la cola esperando (sin bloquear hilos) a que haya mensajes.
            await foreach (byte[] message in _outgoing.Reader.ReadAllAsync(cancellationToken))
            {
                await _socket.SendAsync(message.AsMemory(), WebSocketMessageType.Text, endOfMessage: true, cancellationToken);
            }
        }
        catch (Exception exception) when (exception is WebSocketException or OperationCanceledException)
        {
            // Conexión perdida o servidor apagándose: el bucle de recepción se encarga del resto.
        }
    }
}
