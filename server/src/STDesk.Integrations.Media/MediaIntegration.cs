using System.Text.Json;
using Microsoft.Extensions.Logging;
using STDesk.Core.Integrations;
using STDesk.Core.State;
using STDesk.Integrations.Media.Ports;

namespace STDesk.Integrations.Media;

/// <summary>
/// Integración "media": reproducir/pausar, siguiente y anterior (en la app actual o en una
/// concreta), y publica lo que suena.
/// </summary>
/// <remarks>
/// Esta clase NO conoce Windows: solo usa el puerto <see cref="IMediaController"/>.
/// Las dependencias llegan por el constructor (inyección de dependencias); no las crea ella.
/// En C++ sería como recibir referencias en el constructor en lugar de hacer <c>new</c> dentro.
/// </remarks>
public sealed class MediaIntegration : IIntegration
{
    public const string IntegrationId = "media";

    /// <summary>Topic con la sesión actual (la que Windows considera activa).</summary>
    public const string NowPlayingTopic = IntegrationId + ".nowPlaying";

    /// <summary>Topic con todas las sesiones abiertas.</summary>
    public const string SessionsTopic = IntegrationId + ".sessions";

    /// <summary>Argumento opcional de las acciones: filtro de app ("spotify", "brave"...).</summary>
    public const string SourceArgument = "source";

    // Cada cuánto se consultan las sesiones. Se usa sondeo (polling) en lugar de los eventos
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

        // Las tres acciones comparten la misma lógica; solo cambia el comando. La lambda recibe
        // los argumentos JSON del teléfono (que pueden traer "source").
        Actions =
        [
            new IntegrationAction("playPause", "Play / pause",
                (arguments, cancellationToken) => SendAsync(MediaCommand.TogglePlayPause, arguments, cancellationToken)),
            new IntegrationAction("next", "Next track",
                (arguments, cancellationToken) => SendAsync(MediaCommand.NextTrack, arguments, cancellationToken)),
            new IntegrationAction("previous", "Previous track",
                (arguments, cancellationToken) => SendAsync(MediaCommand.PreviousTrack, arguments, cancellationToken)),
        ];
    }

    public string Id => IntegrationId;

    public string DisplayName => "Media";

    public IReadOnlyList<IntegrationAction> Actions { get; }

    /// <summary>
    /// Bucle de fondo: consulta las sesiones y publica los dos topics cuando cambian.
    /// </summary>
    public async Task RunAsync(CancellationToken cancellationToken)
    {
        // PeriodicTimer: temporizador asíncrono que no bloquea ningún hilo mientras espera
        // (a diferencia de un sleep dentro de un std::thread).
        using var timer = new PeriodicTimer(PollInterval);

        NowPlaying? lastNowPlaying = null;
        IReadOnlyList<MediaSessionInfo>? lastSessions = null;
        bool lastReadFailed = false;

        do
        {
            try
            {
                IReadOnlyList<MediaSessionInfo> sessions = await _mediaController.GetSessionsAsync(cancellationToken);
                lastReadFailed = false;

                // La sesión actual se deduce de la lista: así hay una sola consulta a Windows.
                NowPlaying nowPlaying =
                    sessions.FirstOrDefault(session => session.IsCurrent)?.ToNowPlaying() ?? NowPlaying.Nothing;

                // Igualdad por valor del record: compara todos los campos de una vez.
                if (nowPlaying != lastNowPlaying)
                {
                    lastNowPlaying = nowPlaying;
                    _statePublisher.Publish(NowPlayingTopic, nowPlaying);
                    LogNowPlaying(nowPlaying);
                }

                // Las listas no se comparan por valor con "!=" (compararía referencias, como dos
                // punteros en C++): SequenceEqual compara elemento a elemento.
                if (lastSessions is null || !sessions.SequenceEqual(lastSessions))
                {
                    lastSessions = sessions;
                    _statePublisher.Publish(SessionsTopic, new MediaSessionsState(sessions));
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

    /// <summary>
    /// Ejecuta un comando. Sin "source", en la app actual (con respaldo de teclas); con
    /// "source", solo en la app indicada, o error si no está abierta.
    /// </summary>
    private async Task SendAsync(MediaCommand command, JsonElement? arguments, CancellationToken cancellationToken)
    {
        string? source = ReadSource(arguments);
        if (source is null)
        {
            await _mediaController.SendAsync(command, sourceApp: null, cancellationToken);
            return;
        }

        IReadOnlyList<MediaSessionInfo> sessions = await _mediaController.GetSessionsAsync(cancellationToken);

        // IntegrationActionException: el núcleo envía este mensaje tal cual al teléfono.
        MediaSessionInfo target = MediaSourceFilter.FindSession(sessions, source)
            ?? throw new IntegrationActionException($"No media session for '{source}'.");

        bool accepted = await _mediaController.SendAsync(command, target.SourceApp, cancellationToken);
        if (!accepted)
        {
            throw new IntegrationActionException($"The media session for '{source}' did not accept the command.");
        }
    }

    /// <summary>
    /// Lee el argumento "source". null si no viene o está vacío (= app actual).
    /// </summary>
    private static string? ReadSource(JsonElement? arguments)
    {
        // Pattern matching: "arguments es un JsonElement cuyo ValueKind es Object".
        if (arguments is not { ValueKind: JsonValueKind.Object } argumentsObject ||
            !argumentsObject.TryGetProperty(SourceArgument, out JsonElement value) ||
            value.ValueKind == JsonValueKind.Null)
        {
            return null;
        }

        if (value.ValueKind != JsonValueKind.String)
        {
            throw new IntegrationActionException($"'{SourceArgument}' must be a string.");
        }

        string? text = value.GetString();
        return string.IsNullOrWhiteSpace(text) ? null : text.Trim();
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
