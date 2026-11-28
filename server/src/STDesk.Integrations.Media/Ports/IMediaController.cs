namespace STDesk.Integrations.Media.Ports;

/// <summary>
/// Puerto (arquitectura hexagonal): lo que la integración NECESITA del sistema para funcionar.
/// </summary>
/// <remarks>
/// La lógica de <see cref="MediaIntegration"/> solo conoce esta interfaz. Gracias a eso:
///   • en los tests se sustituye por una implementación falsa, sin Spotify ni Windows;
///   • para soportar Linux/macOS bastaría con escribir otro adaptador.
/// </remarks>
public interface IMediaController
{
    /// <summary>Lee qué está sonando ahora.</summary>
    Task<NowPlaying> GetNowPlayingAsync(CancellationToken cancellationToken);

    Task TogglePlayPauseAsync(CancellationToken cancellationToken);

    Task NextTrackAsync(CancellationToken cancellationToken);

    Task PreviousTrackAsync(CancellationToken cancellationToken);
}
