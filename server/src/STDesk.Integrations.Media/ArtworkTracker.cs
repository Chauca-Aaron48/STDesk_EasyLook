using STDesk.Core.Assets;
using STDesk.Integrations.Media.Ports;

namespace STDesk.Integrations.Media;

/// <summary>
/// Añade a cada sesión el id de su carátula, leyéndola solo cuando cambia la canción.
/// </summary>
/// <remarks>
/// Leer la imagen cada segundo sería un desperdicio: solo cambia con la canción. Pero al cambiar
/// de canción, Windows a veces da los datos nuevos antes que la carátula nueva (Spotify lo hace
/// a menudo). Por eso, tras cada cambio se lee varias veces seguidas (<see cref="ReadsPerTrack"/>)
/// y se queda la última.
///
/// No es seguro usarla desde varios hilos a la vez: la usa solo el bucle de la integración.
/// </remarks>
internal sealed class ArtworkTracker
{
    /// <summary>Cuántas veces se lee la carátula tras un cambio de canción (una por sondeo).</summary>
    public const int ReadsPerTrack = 3;

    private readonly IMediaController _mediaController;
    private readonly IAssetStore _assetStore;

    // Por app (SourceApp): canción actual, id de su carátula y lecturas hechas.
    private readonly Dictionary<string, Entry> _entries = [];

    public ArtworkTracker(IMediaController mediaController, IAssetStore assetStore)
    {
        _mediaController = mediaController;
        _assetStore = assetStore;
    }

    /// <summary>Devuelve las mismas sesiones con <see cref="MediaSessionInfo.ArtworkId"/> relleno.</summary>
    public async Task<IReadOnlyList<MediaSessionInfo>> AttachAsync(
        IReadOnlyList<MediaSessionInfo> sessions,
        CancellationToken cancellationToken)
    {
        var result = new List<MediaSessionInfo>(sessions.Count);
        foreach (MediaSessionInfo session in sessions)
        {
            string track = TrackKey(session);
            if (!_entries.TryGetValue(session.SourceApp, out Entry? entry) || entry.Track != track)
            {
                // Canción nueva: aún no se sabe su carátula.
                MediaArtwork? appIcon = entry?.AppIcon ??
                    await _mediaController.GetAppIconAsync(session.SourceApp, cancellationToken);
                entry = new Entry(track, ArtworkId: null, Reads: 0, AppIcon: appIcon);
            }

            if (entry.Reads < ReadsPerTrack)
            {
                MediaArtwork? artwork = await _mediaController.GetArtworkAsync(session.SourceApp, cancellationToken);
                string? artworkId = artwork is null ? null : _assetStore.Add(artwork.Content, artwork.ContentType);
                entry = entry with { ArtworkId = artworkId ?? entry.ArtworkId, Reads = entry.Reads + 1 };
            }

            _entries[session.SourceApp] = entry;
            string? appIconId = entry.AppIcon is { } icon ? _assetStore.Add(icon.Content, icon.ContentType) : null;
            result.Add(session with { ArtworkId = entry.ArtworkId, AppIconId = appIconId });
        }

        // Se olvidan las apps que ya no suenan, para no acumular memoria.
        foreach (string sourceApp in _entries.Keys.Except(sessions.Select(session => session.SourceApp)).ToList())
        {
            _entries.Remove(sourceApp);
        }

        return result;
    }

    /// <summary>Identifica la canción: si cambia cualquiera de estos datos, es otra.</summary>
    private static string TrackKey(MediaSessionInfo session) =>
        $"{session.Title}\n{session.Artist}\n{session.AlbumTitle}";

    private sealed record Entry(string Track, string? ArtworkId, int Reads, MediaArtwork? AppIcon);
}
