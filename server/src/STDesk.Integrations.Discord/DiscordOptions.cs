namespace STDesk.Integrations.Discord;

/// <summary>
/// Datos de la aplicación de Discord del usuario (portal de desarrolladores de Discord, pestaña
/// OAuth2). Se leen de la sección "Discord" de la configuración.
/// </summary>
/// <remarks>
/// El Client Secret no debe subirse al repositorio: va en <c>appsettings.Local.json</c>, que git
/// ignora.
/// </remarks>
public sealed class DiscordOptions
{
    public const string SectionName = "Discord";

    public string ClientId { get; set; } = "";

    public string ClientSecret { get; set; } = "";

    /// <summary>
    /// URI de redirección registrada en la aplicación. Discord la exige al canjear el código de
    /// autorización aunque no se abra nunca.
    /// </summary>
    public string RedirectUri { get; set; } = "http://localhost";

    public bool IsConfigured => !string.IsNullOrWhiteSpace(ClientId) && !string.IsNullOrWhiteSpace(ClientSecret);
}
