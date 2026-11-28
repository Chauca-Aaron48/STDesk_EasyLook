using Microsoft.Extensions.Logging;
using STDesk.Core.Integrations;
using STDesk.Core.State;
using STDesk.Integrations.Media.Ports;

namespace STDesk.Integrations.Media;

/// <summary>
/// Integración "media": reproducir/pausar, siguiente, anterior, y publica lo que suena.
/// </summary>
/// <remarks>
/// Esta clase NO conoce Windows: solo usa el puerto <see cref="IMediaController"/>.
/// Las dependencias llegan por el constructor (inyección de dependencias); no las crea ella.
/// En C++ sería como recibir referencias en el constructor en lugar de hacer <c>new</c> dentro.
/// </remarks>
public sealed class MediaIntegration : IIntegration
{
    public const string IntegrationId = "media";
    public const string NowPlayingTopic = IntegrationId + ".nowPlaying";

    // Cada cuánto se consulta la canción actual. Se usa sondeo (polling) en lugar de los eventos
    // de Windows porque esos eventos son poco fiables con Spotify (a veces no se disparan).
    private static readonly TimeSpan PollInterval = TimeSpan.FromSeconds(1);

    private readonly IMediaController _mediaController;
    private readonly IStatePublisher _statePublisher;
    private readonly ILogger<MediaIntegration> _logger;

    public MediaIntegration(
        IMediaController mediaController,
        IStatePublisher statePublisher,
        ILogger<MediaIntegration> logger)
    {
        _mediaController = mediaController;
        _statePublisher = statePublisher;
        _logger = logger;

        // Las acciones se declaran una sola vez. Los métodos del controlador encajan directamente
        // como handler porque tienen la firma: Task Metodo(CancellationToken).
        Actions =
        [
            IntegrationAction.Create("playPause", "Play / pause", _mediaController.TogglePlayPauseAsync),
            IntegrationAction.Create("next", "Next track", _mediaController.NextTrackAsync),
            IntegrationAction.Create("previous", "Previous track", _mediaController.PreviousTrackAsync),
        ];
    }

    public string Id => IntegrationId;

    public string DisplayName => "Media";

    public IReadOnlyList<IntegrationAction> Actions { get; }

    /// <summary>Bucle de fondo: consulta la canción actual y la publica cuando cambia.</summary>
    public async Task RunAsync(CancellationToken cancellationToken)
    {
        // PeriodicTimer: temporizador asíncrono que no bloquea ningún hilo mientras espera
        // (a diferencia de un sleep dentro de un std::thread).
        using var timer = new PeriodicTimer(PollInterval);

        NowPlaying? lastPublished = null;
        bool lastReadFailed = false;

        do
        {
            try
            {
                NowPlaying current = await _mediaController.GetNowPlayingAsync(cancellationToken);
                lastReadFailed = false;

                // Igualdad por valor del record: compara todos los campos de una vez.
                if (current != lastPublished)
                {
                    lastPublished = current;
                    _statePublisher.Publish(NowPlayingTopic, current);
                    LogNowPlaying(current);
                }
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                // Solo se registra el PRIMER fallo de una racha, para no llenar la consola con
                // el mismo error cada segundo.
                if (!lastReadFailed)
                {
                    _logger.MediaSessionReadFailed(exception);
                    lastReadFailed = true;
                }
            }
        }
        while (await timer.WaitForNextTickAsync(cancellationToken));
    }

    private void LogNowPlaying(NowPlaying nowPlaying)
    {
        if (!nowPlaying.HasSession)
        {
            _logger.NothingPlaying();
            return;
        }

        // Los métodos de log están definidos en MediaLog.cs (ver allí por qué).
        _logger.NowPlayingChanged(
            nowPlaying.IsPlaying ? "Playing" : "Paused",
            nowPlaying.Title,
            nowPlaying.Artist,
            nowPlaying.SourceApp);
    }
}
