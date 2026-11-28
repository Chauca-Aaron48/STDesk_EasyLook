namespace STDesk.Integrations.Media.Ports;

/// <summary>Lo que está sonando ahora mismo en el PC.</summary>
/// <param name="HasSession">Si hay algún reproductor activo.</param>
/// <param name="Title">Título de la canción o del vídeo.</param>
/// <param name="Artist">Artista.</param>
/// <param name="AlbumTitle">Álbum (puede venir vacío).</param>
/// <param name="IsPlaying">true si está reproduciendo; false si está en pausa o detenido.</param>
/// <param name="SourceApp">
/// Identificador de la app que reproduce. Ojo: Spotify de la Microsoft Store reporta
/// "SpotifyAB.SpotifyMusic_...!Spotify" en lugar de "Spotify.exe".
/// </param>
/// <remarks>
/// Al ser un <c>record</c>, dos instancias con los mismos valores son iguales (==).
/// La integración lo aprovecha para detectar si la canción cambió con una sola comparación.
/// </remarks>
public sealed record NowPlaying(
    bool HasSession,
    string Title,
    string Artist,
    string AlbumTitle,
    bool IsPlaying,
    string SourceApp)
{
    /// <summary>Estado cuando no hay ningún reproductor activo.</summary>
    public static NowPlaying Nothing { get; } = new(false, "", "", "", false, "");
}
