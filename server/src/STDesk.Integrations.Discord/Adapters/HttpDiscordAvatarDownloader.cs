using STDesk.Integrations.Discord.Ports;

namespace STDesk.Integrations.Discord.Adapters;

/// <summary>Descarga las fotos de perfil del CDN de Discord.</summary>
internal sealed class HttpDiscordAvatarDownloader : IDiscordAvatarDownloader, IDisposable
{
    /// <summary>Tamaño pedido: de sobra para los círculos del teléfono y ligero de enviar.</summary>
    private const int Size = 128;

    private readonly HttpClient _http = new() { Timeout = TimeSpan.FromSeconds(10) };

    public void Dispose() => _http.Dispose();

    public async Task<IconImage?> DownloadAsync(string userId, string avatarHash, CancellationToken cancellationToken)
    {
        // PNG también para las fotos animadas ("a_..."): basta el primer fotograma.
        var url = new Uri(
            $"https://cdn.discordapp.com/avatars/{Uri.EscapeDataString(userId)}/{Uri.EscapeDataString(avatarHash)}.png?size={Size}");
        try
        {
            using HttpResponseMessage response = await _http.GetAsync(url, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                return null;
            }

            byte[] content = await response.Content.ReadAsByteArrayAsync(cancellationToken);
            return content.Length == 0 ? null : new IconImage(content, "image/png");
        }
        catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException && !cancellationToken.IsCancellationRequested)
        {
            return null;
        }
    }
}
