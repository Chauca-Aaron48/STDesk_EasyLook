namespace STDesk.Integrations.Media.Ports;

/// <summary>Una app que está reproduciendo (o tiene algo en pausa) en el PC.</summary>
/// <param name="SourceApp">
/// Identificador de la app tal como lo reporta Windows, p. ej.
/// "SpotifyAB.SpotifyMusic_zpdnekdrzrea0!Spotify" o "Brave". Es la "clave" de la sesión.
/// </param>
/// <param name="Title">Título de la canción o del vídeo.</param>
/// <param name="Artist">Artista.</param>
/// <param name="AlbumTitle">Álbum (puede venir vacío).</param>
/// <param name="IsPlaying">true si está reproduciendo; false si está en pausa o detenida.</param>
/// <param name="IsCurrent">true si es la sesión que Windows considera "actual".</param>
/// <param name="ArtworkId">
/// Id de la carátula en el almacén de archivos (se descarga de <c>/assets/{id}</c>), o null si no
/// tiene. El adaptador no lo rellena: lo añade la integración.
/// </param>
/// <param name="AppIconId">Id del icono de la aplicación en el almacén de imágenes, si está disponible.</param>
public sealed record MediaSessionInfo(
    string SourceApp,
    string Title,
    string Artist,
    string AlbumTitle,
    bool IsPlaying,
    bool IsCurrent,
    string? ArtworkId = null,
    string? AppIconId = null)
{
    /// <summary>Convierte la sesión al formato del topic "media.nowPlaying".</summary>
    public NowPlaying ToNowPlaying() =>
        new(HasSession: true, Title, Artist, AlbumTitle, IsPlaying, SourceApp);
}
