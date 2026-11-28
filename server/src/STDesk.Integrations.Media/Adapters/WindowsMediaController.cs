using STDesk.Integrations.Media.Ports;
using STDesk.Platform.Windows.Input;
using Windows.Foundation;
using Windows.Media.Control;

// Alias para acortar los nombres larguísimos de la API de Windows.
using MediaSession = Windows.Media.Control.GlobalSystemMediaTransportControlsSession;
using MediaSessionManager = Windows.Media.Control.GlobalSystemMediaTransportControlsSessionManager;

namespace STDesk.Integrations.Media.Adapters;

/// <summary>
/// Adaptador (arquitectura hexagonal): implementa <see cref="IMediaController"/> con la API de
/// sesiones multimedia de Windows (GSMTC), la misma que usa el panel de volumen de Windows 10/11.
/// </summary>
/// <remarks>
/// Estrategia para los comandos:
///   1. Preferimos la API de sesiones, porque le habla DIRECTAMENTE a la app que está sonando.
///   2. Si no hay sesión, o la app rechaza el comando, recurrimos a la tecla multimedia
///      equivalente, que funciona con casi cualquier reproductor.
///
/// <c>internal</c>: solo es visible dentro de este proyecto. El resto del sistema la usa a
/// través de la interfaz, nunca directamente.
/// </remarks>
internal sealed class WindowsMediaController : IMediaController
{
    private readonly IKeyboardSimulator _keyboard;

    // El "manager" se pide a Windows una sola vez y se reutiliza. Lazy<T> garantiza que se
    // cree una única vez aunque varios hilos lo pidan a la vez (como std::call_once en C++).
    private readonly Lazy<Task<MediaSessionManager>> _sessionManager =
        new(() => MediaSessionManager.RequestAsync().AsTask());

    public WindowsMediaController(IKeyboardSimulator keyboard)
    {
        _keyboard = keyboard;
    }

    public async Task<NowPlaying> GetNowPlayingAsync(CancellationToken cancellationToken)
    {
        MediaSession? session = await GetCurrentSessionAsync(cancellationToken);
        if (session is null)
        {
            return NowPlaying.Nothing;
        }

        var properties = await session.TryGetMediaPropertiesAsync().AsTask(cancellationToken);
        var playbackStatus = session.GetPlaybackInfo().PlaybackStatus;

        // Las APIs de Windows pueden devolver null aunque no lo declaren; "??" lo normaliza a "".
        return new NowPlaying(
            HasSession: true,
            Title: properties.Title ?? "",
            Artist: properties.Artist ?? "",
            AlbumTitle: properties.AlbumTitle ?? "",
            IsPlaying: playbackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing,
            SourceApp: session.SourceAppUserModelId ?? "");
    }

    public Task TogglePlayPauseAsync(CancellationToken cancellationToken) =>
        SendCommandAsync(session => session.TryTogglePlayPauseAsync(), VirtualKey.MediaPlayPause, cancellationToken);

    public Task NextTrackAsync(CancellationToken cancellationToken) =>
        SendCommandAsync(session => session.TrySkipNextAsync(), VirtualKey.MediaNextTrack, cancellationToken);

    public Task PreviousTrackAsync(CancellationToken cancellationToken) =>
        SendCommandAsync(session => session.TrySkipPreviousAsync(), VirtualKey.MediaPreviousTrack, cancellationToken);

    /// <summary>Envía un comando a la sesión actual o, si no es posible, pulsa la tecla equivalente.</summary>
    /// <param name="command">Lambda que ejecuta el comando sobre la sesión (como un functor en C++).</param>
    /// <param name="fallbackKey">Tecla multimedia a usar si la sesión no está disponible.</param>
    /// <param name="cancellationToken">Permite abortar la operación (p. ej. al cerrar el servidor).</param>
    private async Task SendCommandAsync(
        Func<MediaSession, IAsyncOperation<bool>> command,
        VirtualKey fallbackKey,
        CancellationToken cancellationToken)
    {
        MediaSession? session = await GetCurrentSessionAsync(cancellationToken);

        if (session is not null && await command(session).AsTask(cancellationToken))
        {
            return;
        }

        _keyboard.Press(fallbackKey);
    }

    private async Task<MediaSession?> GetCurrentSessionAsync(CancellationToken cancellationToken)
    {
        MediaSessionManager manager = await _sessionManager.Value.WaitAsync(cancellationToken);
        return manager.GetCurrentSession();
    }
}
