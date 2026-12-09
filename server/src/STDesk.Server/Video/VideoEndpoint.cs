using System.Net.WebSockets;
using STDesk.Core.Video;
using STDesk.Server.Logging;

namespace STDesk.Server.Video;

/// <summary>
/// Atiende <c>/video/{id}</c>: un WebSocket por el que se envía cada fotograma de una
/// <see cref="IVideoSource"/> como un mensaje binario (una imagen JPEG completa).
/// </summary>
/// <remarks>
/// Va aparte del WebSocket principal (<c>/ws</c>) para que el vídeo, que pesa mucho, no retrase
/// los mensajes de estado ni las respuestas a las acciones.
/// </remarks>
internal sealed class VideoEndpoint
{
    private readonly Dictionary<string, IVideoSource> _sources;
    private readonly ILogger<VideoEndpoint> _logger;

    public VideoEndpoint(IEnumerable<IVideoSource> sources, ILogger<VideoEndpoint> logger)
    {
        _sources = sources.ToDictionary(source => source.Id, StringComparer.OrdinalIgnoreCase);
        _logger = logger;
    }

    public async Task HandleAsync(HttpContext context, string sourceId)
    {
        if (!_sources.TryGetValue(sourceId, out IVideoSource? source))
        {
            context.Response.StatusCode = StatusCodes.Status404NotFound;
            return;
        }

        if (!context.WebSockets.IsWebSocketRequest)
        {
            context.Response.StatusCode = StatusCodes.Status400BadRequest;
            return;
        }

        using WebSocket socket = await context.WebSockets.AcceptWebSocketAsync();
        string remoteAddress = context.Connection.RemoteIpAddress?.ToString() ?? "unknown";
        _logger.VideoClientConnected(remoteAddress, source.Id);

        // Se cancela si el teléfono cierra el vídeo, se desconecta o el servidor se apaga.
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(context.RequestAborted);
        Task receiving = ReceiveUntilClosedAsync(socket, stop);

        try
        {
            await foreach (VideoFrame frame in source.ReadFramesAsync(stop.Token))
            {
                await socket.SendAsync(frame.Jpeg, WebSocketMessageType.Binary, endOfMessage: true, stop.Token);
            }

            // La fuente terminó (se cerró la ventana): se avisa al teléfono con un cierre normal.
            if (socket.State == WebSocketState.Open)
            {
                await socket.CloseOutputAsync(WebSocketCloseStatus.NormalClosure, "Source ended", CancellationToken.None);
            }
        }
        catch (Exception exception) when (exception is WebSocketException or OperationCanceledException)
        {
            // El teléfono se fue o el servidor se cierra: no es un error.
        }
        finally
        {
            await stop.CancelAsync();
            await receiving;
            _logger.VideoClientDisconnected(remoteAddress, source.Id);
        }
    }

    /// <summary>
    /// El teléfono no envía nada por aquí, pero hay que leer igualmente: así se responden sus
    /// pings y se detecta cuándo cierra el vídeo.
    /// </summary>
    private static async Task ReceiveUntilClosedAsync(WebSocket socket, CancellationTokenSource stop)
    {
        byte[] buffer = new byte[256];
        try
        {
            while (true)
            {
                WebSocketReceiveResult result = await socket.ReceiveAsync(buffer, stop.Token);
                if (result.MessageType == WebSocketMessageType.Close)
                {
                    break;
                }
            }
        }
        catch (Exception exception) when (exception is WebSocketException or OperationCanceledException)
        {
            // Conexión cortada o vídeo terminado.
        }
        finally
        {
            await stop.CancelAsync();
        }
    }
}
