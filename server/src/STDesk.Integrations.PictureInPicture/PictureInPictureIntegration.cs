using Microsoft.Extensions.Logging;
using STDesk.Core.Integrations;
using STDesk.Core.State;
using STDesk.Integrations.PictureInPicture.Ports;

namespace STDesk.Integrations.PictureInPicture;

/// <summary>
/// Integración "pip": vigila si hay una ventana flotante de imagen en imagen y lo publica en
/// <c>pip.window</c>. El vídeo no va por aquí, sino por <see cref="PipVideoSource"/>.
/// </summary>
/// <remarks>
/// No tiene acciones propias: para pausar o cambiar de vídeo, el teléfono usa las acciones
/// <c>media.*</c> con <c>source</c> igual al navegador.
/// </remarks>
public sealed class PictureInPictureIntegration : IIntegration
{
    public const string IntegrationId = "pip";

    /// <summary>Topic con la ventana flotante abierta (o cerrada).</summary>
    public const string WindowTopic = IntegrationId + ".window";

    // Windows no avisa al abrir o cerrar una ventana de otro proceso: se consulta cada segundo.
    private static readonly TimeSpan PollInterval = TimeSpan.FromSeconds(1);

    private readonly IPipWindowFinder _windowFinder;
    private readonly IWindowHider _windowHider;
    private readonly IStatePublisher _statePublisher;
    private readonly ILogger<PictureInPictureIntegration> _logger;
    private readonly TimeProvider _timeProvider;

    public PictureInPictureIntegration(
        IPipWindowFinder windowFinder,
        IWindowHider windowHider,
        IStatePublisher statePublisher,
        ILogger<PictureInPictureIntegration> logger,
        TimeProvider? timeProvider = null)
    {
        _windowFinder = windowFinder;
        _windowHider = windowHider;
        _statePublisher = statePublisher;
        _logger = logger;
        _timeProvider = timeProvider ?? TimeProvider.System;
    }

    public string Id => IntegrationId;

    public string DisplayName => "Picture in picture";

    public IReadOnlyList<IntegrationAction> Actions { get; } = [];

    public async Task RunAsync(CancellationToken cancellationToken)
    {
        PipWindowState? lastState = null;
        bool lastReadFailed = false;

        while (true)
        {
            try
            {
                PipWindow? window = _windowFinder.Find();
                lastReadFailed = false;

                // Si el servidor se cerró de golpe mientras el vídeo estaba en el teléfono, la
                // ventana se quedó fuera de la pantalla: se devuelve a la vista.
                if (window is not null)
                {
                    _windowHider.BringBackIfStranded(window.Handle);
                }

                PipWindowState state = PipWindowState.From(window);

                if (state != lastState)
                {
                    lastState = state;
                    _statePublisher.Publish(WindowTopic, state);
                    if (state.IsOpen)
                    {
                        _logger.WindowOpened(state.SourceApp, state.Title, state.Width, state.Height);
                    }
                    else
                    {
                        _logger.WindowClosed();
                    }
                }
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                if (!lastReadFailed)
                {
                    _logger.WindowSearchFailed(exception);
                    lastReadFailed = true;
                }
            }

            await Task.Delay(PollInterval, _timeProvider, cancellationToken);
        }
    }
}
