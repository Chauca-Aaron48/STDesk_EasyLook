using System.Net.Http.Json;
using System.Text.Json.Serialization;
using STDesk.Integrations.Discord.Ports;

namespace STDesk.Integrations.Discord.Adapters;

/// <summary>Canjea y renueva tokens con la API web de Discord (OAuth2).</summary>
internal sealed class HttpDiscordOAuth : IDiscordOAuth, IDisposable
{
    private static readonly Uri TokenEndpoint = new("https://discord.com/api/v10/oauth2/token");

    private readonly DiscordOptions _options;
    private readonly TimeProvider _timeProvider;
    private readonly HttpClient _http = new() { Timeout = TimeSpan.FromSeconds(15) };

    public HttpDiscordOAuth(DiscordOptions options, TimeProvider? timeProvider = null)
    {
        _options = options;
        _timeProvider = timeProvider ?? TimeProvider.System;
    }

    public Task<DiscordTokens> ExchangeCodeAsync(string code, CancellationToken cancellationToken) =>
        RequestAsync(
            new Dictionary<string, string>
            {
                ["grant_type"] = "authorization_code",
                ["code"] = code,
                ["redirect_uri"] = _options.RedirectUri,
            },
            cancellationToken);

    public Task<DiscordTokens> RefreshAsync(string refreshToken, CancellationToken cancellationToken) =>
        RequestAsync(
            new Dictionary<string, string>
            {
                ["grant_type"] = "refresh_token",
                ["refresh_token"] = refreshToken,
            },
            cancellationToken);

    public void Dispose() => _http.Dispose();

    private async Task<DiscordTokens> RequestAsync(Dictionary<string, string> fields, CancellationToken cancellationToken)
    {
        fields["client_id"] = _options.ClientId;
        fields["client_secret"] = _options.ClientSecret;

        HttpResponseMessage response;
        try
        {
            using var content = new FormUrlEncodedContent(fields);
            response = await _http.PostAsync(TokenEndpoint, content, cancellationToken);
        }
        catch (HttpRequestException exception)
        {
            throw new DiscordOAuthException($"Could not reach Discord: {exception.Message}");
        }

        using (response)
        {
            if (!response.IsSuccessStatusCode)
            {
                // El cuerpo dice el motivo ("invalid_client", "invalid_grant"...), nunca el secreto.
                string body = await response.Content.ReadAsStringAsync(cancellationToken);
                throw new DiscordOAuthException($"{(int)response.StatusCode} {body}");
            }

            TokenResponse token = await response.Content.ReadFromJsonAsync<TokenResponse>(cancellationToken)
                ?? throw new DiscordOAuthException("Empty token response.");
            return new DiscordTokens(
                token.AccessToken,
                token.RefreshToken,
                _timeProvider.GetUtcNow().AddSeconds(token.ExpiresIn));
        }
    }

    private sealed record TokenResponse(
        [property: JsonPropertyName("access_token")] string AccessToken,
        [property: JsonPropertyName("refresh_token")] string RefreshToken,
        [property: JsonPropertyName("expires_in")] int ExpiresIn);
}
