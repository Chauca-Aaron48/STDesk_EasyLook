using STDesk.Core.Integrations;
using STDesk.Server.Logging;

namespace STDesk.Server.Integrations;

/// <summary>
/// Supervisor de plugins: ejecuta el trabajo de fondo (<see cref="IIntegration.RunAsync"/>) de
/// todas las integraciones en paralelo y aisladas entre sí.
/// </summary>
/// <remarks>
/// <see cref="BackgroundService"/> es un servicio que el host arranca al iniciar la aplicación y
/// detiene (cancelando el token) al cerrarla. Sustituye al antiguo "Task.Run" sin control.
/// </remarks>
internal sealed class IntegrationHost : BackgroundService
{
    // Pausa antes de reiniciar una integración que falló, para no entrar en un bucle de errores
    // que consuma CPU si el fallo es persistente.
    private static readonly TimeSpan RestartDelay = TimeSpan.FromSeconds(5);

    private readonly IReadOnlyList<IIntegration> _integrations;
    private readonly ILogger<IntegrationHost> _logger;

    public IntegrationHost(IEnumerable<IIntegration> integrations, ILogger<IntegrationHost> logger)
    {
        _integrations = [.. integrations];
        _logger = logger;
    }

    protected override Task ExecuteAsync(CancellationToken stoppingToken)
    {
        foreach (IIntegration integration in _integrations)
        {
            _logger.IntegrationLoaded(integration.Id, integration.Actions.Count);
        }

        // Todas en paralelo; el servicio termina cuando terminan todas.
        return Task.WhenAll(_integrations.Select(integration => RunIsolatedAsync(integration, stoppingToken)));
    }

    /// <summary>
    /// Ejecuta una integración de forma que un fallo suyo NUNCA tumbe al servidor ni a las demás.
    /// </summary>
    private async Task RunIsolatedAsync(IIntegration integration, CancellationToken stoppingToken)
    {
        // Cede el hilo de inmediato: así una integración que haga trabajo síncrono al empezar
        // no retrasa el arranque de las siguientes.
        await Task.Yield();

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await integration.RunAsync(stoppingToken);
                return; // Terminó con normalidad (p. ej. no tiene trabajo de fondo).
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return; // El servidor se está cerrando.
            }
            catch (Exception exception)
            {
                _logger.IntegrationCrashed(exception, integration.Id, RestartDelay);
            }

            try
            {
                await Task.Delay(RestartDelay, stoppingToken);
            }
            catch (OperationCanceledException)
            {
                return;
            }
        }
    }
}
