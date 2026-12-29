namespace STDesk.Integrations.Discord.Ports;

/// <summary>
/// Puerto: canjea con la API web de Discord el código de autorización por un token, o renueva
/// un token caducado.
/// </summary>
public interface IDiscordOAuth
{
    Task<DiscordTokens> ExchangeCodeAsync(string code, CancellationToken cancellationToken);

    Task<DiscordTokens> RefreshAsync(string refreshToken, CancellationToken cancellationToken);
}

/// <summary>Token de acceso de Discord y el que sirve para renovarlo.</summary>
public sealed record DiscordTokens(string AccessToken, string RefreshToken, DateTimeOffset ExpiresAt);

/// <summary>La API web de Discord rechazó la petición (credenciales o URI de redirección incorrectas).</summary>
public sealed class DiscordOAuthException(string message) : Exception(message);
