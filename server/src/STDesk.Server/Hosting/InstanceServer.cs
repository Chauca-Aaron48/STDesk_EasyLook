using System.IO.Pipes;
using STDesk.Server.Logging;

namespace STDesk.Server.Hosting;

/// <summary>
/// Escucha a las otras copias de STDesk que se abren mientras este servidor está en marcha (ver
/// <see cref="SingleInstance"/>) y les responde con <see cref="InstanceCommandHandler"/>. Atiende
/// de una en una: son órdenes de una persona, no tráfico.
/// </summary>
internal sealed class InstanceServer : BackgroundService
{
    /// <summary>Tiempo máximo para que el otro proceso envíe su orden una vez conectado.</summary>
    private static readonly TimeSpan RequestTimeout = TimeSpan.FromSeconds(5);

    private readonly string _pipeName;
    private readonly InstanceCommandHandler _handler;
    private readonly ILogger<InstanceServer> _logger;

    public InstanceServer(string pipeName, InstanceCommandHandler handler, ILogger<InstanceServer> logger)
    {
        _pipeName = pipeName;
        _handler = handler;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            NamedPipeServerStream pipe;
            try
            {
                pipe = InstanceChannel.CreateServer(_pipeName);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                // P. ej. otro proceso (ajeno a la marca de instancia única) ya usa el nombre.
                _logger.InstanceChannelUnavailable(exception.Message);
                return;
            }

            await using (pipe)
            {
                try
                {
                    await pipe.WaitForConnectionAsync(stoppingToken);
                    await HandleAsync(pipe, stoppingToken);
                }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                {
                    return;
                }
                catch (Exception exception) when (exception is IOException or OperationCanceledException)
                {
                    // El otro proceso se fue a medias o envió algo que no se entiende.
                    _logger.InstanceRequestRejected(exception.Message);
                }
            }
        }
    }

    private async Task HandleAsync(Stream pipe, CancellationToken stoppingToken)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken);
        timeout.CancelAfter(RequestTimeout);

        InstanceRequest? request = await InstanceChannel.ReadAsync<InstanceRequest>(pipe, timeout.Token);
        if (request is null)
        {
            return;
        }

        if (_logger.IsEnabled(LogLevel.Information))
        {
            _logger.InstanceCommandReceived(request.Describe());
        }

        await InstanceChannel.WriteAsync(pipe, _handler.Handle(request), timeout.Token);
    }
}
