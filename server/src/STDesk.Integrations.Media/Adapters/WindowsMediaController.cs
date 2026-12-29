using STDesk.Integrations.Media.Ports;
using STDesk.Platform.Windows.Icons;
using STDesk.Platform.Windows.Input;
using Windows.Foundation;
using Windows.Media.Control;
using Windows.Storage.Streams;

// Alias para acortar los nombres larguísimos de la API de Windows.
using MediaSession = Windows.Media.Control.GlobalSystemMediaTransportControlsSession;
using MediaSessionManager = Windows.Media.Control.GlobalSystemMediaTransportControlsSessionManager;

namespace STDesk.Integrations.Media.Adapters;

/// <summary>
/// Adaptador (arquitectura hexagonal): implementa <see cref="IMediaController"/> con la API de
/// sesiones multimedia de Windows (GSMTC), la misma que usa el panel de volumen de Windows 10/11.
/// </summary>
/// <remarks>
/// Windows mantiene una sesión por cada app que reproduce (Spotify, Brave...) y marca una como
/// "actual". Este adaptador puede leerlas todas y hablarle a cualquiera de ellas.
///
/// Estrategia para los comandos sin app concreta:
///   1. Preferimos la API de sesiones, porque le habla DIRECTAMENTE a la app que está sonando.
///   2. Si no hay sesión, o la app rechaza el comando, recurrimos a la tecla multimedia
///      equivalente, que funciona con casi cualquier reproductor.
///
/// <c>internal</c>: solo es visible dentro de este proyecto. El resto del sistema la usa a
/// través de la interfaz, nunca directamente.
/// </remarks>
internal sealed class WindowsMediaController : IMediaController
{
    /// <summary>Tamaño máximo de una carátula; una mayor se ignora (ninguna app real llega a esto).</summary>
    private const ulong MaxArtworkBytes = 4 * 1024 * 1024;

    private readonly IKeyboardSimulator _keyboard;

    // El "manager" se pide a Windows una sola vez y se reutiliza. Lazy<T> garantiza que se
    // cree una única vez aunque varios hilos lo pidan a la vez (como std::call_once en C++).
    private readonly Lazy<Task<MediaSessionManager>> _sessionManager =
        new(() => Task.Run(() => MediaSessionManager.RequestAsync().AsTask()));

    public WindowsMediaController(IKeyboardSimulator keyboard)
    {
        _keyboard = keyboard;
    }

    public async Task<IReadOnlyList<MediaSessionInfo>> GetSessionsAsync(CancellationToken cancellationToken)
    {
        MediaSessionManager manager = await GetManagerAsync(cancellationToken);
        string? currentSourceApp = manager.GetCurrentSession()?.SourceAppUserModelId;
        bool currentAssigned = false;

        var sessions = new List<MediaSessionInfo>();
        foreach (MediaSession session in manager.GetSessions())
        {
            string sourceApp = session.SourceAppUserModelId ?? "";

            // Dos ventanas de la misma app comparten identificador: solo la primera se marca
            // como actual, para que como mucho haya una.
            bool isCurrent = !currentAssigned && currentSourceApp is not null && sourceApp == currentSourceApp;
            currentAssigned |= isCurrent;

            sessions.Add(await ReadSessionAsync(session, sourceApp, isCurrent, cancellationToken));
        }

        return sessions;
    }

    public async Task WaitForChangeAsync(TimeSpan maxWait, CancellationToken cancellationToken)
    {
        MediaSessionManager manager = await GetManagerAsync(cancellationToken);
        var changed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var subscribed = new List<MediaSession>();

        void OnSessionsChanged(MediaSessionManager sender, SessionsChangedEventArgs args) => changed.TrySetResult();
        void OnPlaybackChanged(MediaSession sender, PlaybackInfoChangedEventArgs args) => changed.TrySetResult();

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        manager.SessionsChanged += OnSessionsChanged;
        try
        {
            foreach (MediaSession session in manager.GetSessions())
            {
                session.PlaybackInfoChanged += OnPlaybackChanged;
                subscribed.Add(session);
            }

            Task delay = Task.Delay(maxWait, timeout.Token);
            await await Task.WhenAny(changed.Task, delay);
        }
        finally
        {
            manager.SessionsChanged -= OnSessionsChanged;
            foreach (MediaSession session in subscribed)
            {
                session.PlaybackInfoChanged -= OnPlaybackChanged;
            }

            await timeout.CancelAsync();
        }
    }

    public async Task<MediaArtwork?> GetArtworkAsync(string sourceApp, CancellationToken cancellationToken)
    {
        MediaSessionManager manager = await GetManagerAsync(cancellationToken);
        MediaSession? session = FindSession(manager, sourceApp);
        if (session is null)
        {
            return null;
        }

        // Igual que con los metadatos: si una app falla al dar su carátula, se sigue sin ella.
        try
        {
            GlobalSystemMediaTransportControlsSessionMediaProperties properties =
                await ReadMediaPropertiesAsync(session, cancellationToken);
            IRandomAccessStreamReference? thumbnail = properties?.Thumbnail;
            if (thumbnail is null)
            {
                return null;
            }

            using IRandomAccessStreamWithContentType stream = await thumbnail.OpenReadAsync().AsTask(cancellationToken);
            if (stream.Size is 0 or > MaxArtworkBytes)
            {
                return null;
            }

            // AsStreamForRead convierte el stream de Windows en un Stream normal de .NET.
            using Stream input = stream.AsStreamForRead();
            using var buffer = new MemoryStream((int)stream.Size);
            await input.CopyToAsync(buffer, cancellationToken);

            string contentType = string.IsNullOrEmpty(stream.ContentType) ? "image/png" : stream.ContentType;
            return new MediaArtwork(buffer.ToArray(), contentType);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            return null;
        }
    }

    public async Task<MediaArtwork?> GetAppIconAsync(string sourceApp, CancellationToken cancellationToken)
    {
        AppIcon? icon = await Task.Run(() => WindowsAppIcon.ReadAsync(sourceApp, cancellationToken), cancellationToken);
        return icon is null ? null : new MediaArtwork(icon.Content, icon.ContentType);
    }

    public async Task<bool> SendAsync(MediaCommand command, string? sourceApp, CancellationToken cancellationToken)
    {
        MediaSessionManager manager = await GetManagerAsync(cancellationToken);

        if (sourceApp is null)
        {
            // Sin app concreta: sesión actual y, si falla, la tecla multimedia.
            MediaSession? current = manager.GetCurrentSession();
            if (current is null || !await RunAsync(command, current, cancellationToken))
            {
                _keyboard.Press(KeyFor(command));
            }

            return true;
        }

        // Con app concreta: NUNCA se usan teclas, porque afectarían a otra app.
        MediaSession? target = FindSession(manager, sourceApp);
        return target is not null && await RunAsync(command, target, cancellationToken);
    }

    /// <summary>
    /// Busca la sesión con ese identificador exacto. Si la actual es de esa app, se prefiere
    /// (coherente con <see cref="GetSessionsAsync"/>, que marca esa misma como actual).
    /// </summary>
    private static MediaSession? FindSession(MediaSessionManager manager, string sourceApp)
    {
        MediaSession? current = manager.GetCurrentSession();
        if (current?.SourceAppUserModelId == sourceApp)
        {
            return current;
        }

        return manager.GetSessions().FirstOrDefault(session => session.SourceAppUserModelId == sourceApp);
    }

    private static async Task<MediaSessionInfo> ReadSessionAsync(
        MediaSession session,
        string sourceApp,
        bool isCurrent,
        CancellationToken cancellationToken)
    {
        bool isPlaying = session.GetPlaybackInfo().PlaybackStatus ==
            GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;

        // Algunas apps fallan al dar sus metadatos (p. ej. justo al cerrarse). Mejor publicar la
        // sesión sin título que perder la lista entera por una sola app.
        GlobalSystemMediaTransportControlsSessionMediaProperties? properties;
        try
        {
            properties = await ReadMediaPropertiesAsync(session, cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            properties = null;
        }

        // Las APIs de Windows pueden devolver null aunque no lo declaren; "??" lo normaliza a "".
        return new MediaSessionInfo(
            SourceApp: sourceApp,
            Title: properties?.Title ?? "",
            Artist: properties?.Artist ?? "",
            AlbumTitle: properties?.AlbumTitle ?? "",
            IsPlaying: isPlaying,
            IsCurrent: isCurrent);
    }

    /// <summary>Ejecuta el comando en la sesión. false si la app lo rechaza.</summary>
    private static Task<bool> RunAsync(MediaCommand command, MediaSession session, CancellationToken cancellationToken)
    {
        // switch expression: como un switch de C++ que devuelve un valor. El compilador avisa
        // si falta algún valor del enum.
        IAsyncOperation<bool> operation = command switch
        {
            MediaCommand.TogglePlayPause => session.TryTogglePlayPauseAsync(),
            MediaCommand.NextTrack => session.TrySkipNextAsync(),
            MediaCommand.PreviousTrack => session.TrySkipPreviousAsync(),
            _ => throw new ArgumentOutOfRangeException(nameof(command), command, null),
        };

        return operation.AsTask(cancellationToken);
    }

    private static VirtualKey KeyFor(MediaCommand command) => command switch
    {
        MediaCommand.TogglePlayPause => VirtualKey.MediaPlayPause,
        MediaCommand.NextTrack => VirtualKey.MediaNextTrack,
        MediaCommand.PreviousTrack => VirtualKey.MediaPreviousTrack,
        _ => throw new ArgumentOutOfRangeException(nameof(command), command, null),
    };

    // Inicia la llamada en el grupo de hilos para evitar RPC_E_WRONG_THREAD al
    // consultar sucesivamente sesiones de distintas aplicaciones.
    private static Task<GlobalSystemMediaTransportControlsSessionMediaProperties> ReadMediaPropertiesAsync(
        MediaSession session, CancellationToken cancellationToken) =>
        Task.Run(() => session.TryGetMediaPropertiesAsync().AsTask(cancellationToken), cancellationToken);

    private Task<MediaSessionManager> GetManagerAsync(CancellationToken cancellationToken) =>
        _sessionManager.Value.WaitAsync(cancellationToken);
}
