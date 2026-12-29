namespace STDesk.Integrations.Discord;

/// <summary>Valores de <see cref="DiscordVoiceState.Status"/>.</summary>
public static class DiscordStatus
{
    /// <summary>Falta el Client ID o el Client Secret en la configuración del servidor.</summary>
    public const string NotConfigured = "notConfigured";

    /// <summary>La app de escritorio de Discord no está abierta.</summary>
    public const string DiscordClosed = "discordClosed";

    /// <summary>Discord muestra en el PC la ventana para autorizar a STDesk.</summary>
    public const string WaitingAuthorization = "waitingAuthorization";

    /// <summary>La autorización se rechazó o falló (p. ej. Client Secret incorrecto).</summary>
    public const string AuthorizationFailed = "authorizationFailed";

    /// <summary>Conectado: el resto de campos tienen datos.</summary>
    public const string Connected = "connected";
}

/// <summary>Valores de <see cref="DiscordVoiceState.ConnectionState"/>: cómo va la conexión de voz.</summary>
public static class DiscordConnectionState
{
    public const string Connected = "connected";

    /// <summary>Entrando en el canal o reconectando.</summary>
    public const string Connecting = "connecting";

    /// <summary>Discord no llega al servidor de voz (cortafuegos, red caída...).</summary>
    public const string NoRoute = "noRoute";

    public const string Disconnected = "disconnected";
}

/// <summary>Datos del topic <c>discord.voice</c>.</summary>
/// <param name="Status">Uno de los valores de <see cref="DiscordStatus"/>.</param>
/// <param name="IsMuted">Tu micrófono está silenciado.</param>
/// <param name="IsDeafened">Estás ensordecido (no oyes a nadie).</param>
/// <param name="Channel">Canal de voz en el que estás; null si no estás en ninguno.</param>
/// <param name="Members">Personas del canal, tú incluido.</param>
/// <param name="AppIconId">Icono de Discord en <c>/assets/{id}</c>; null si no se pudo leer.</param>
/// <param name="InputVolume">Volumen de tu micrófono, de 0 a 100; null si Discord aún no lo dijo.</param>
/// <param name="ConnectionState">Uno de <see cref="DiscordConnectionState"/>; null si no estás en un canal.</param>
/// <param name="Ping">Último ping al servidor de voz, en ms; null si no estás en un canal o aún no se midió.</param>
public sealed record DiscordVoiceState(
    string Status,
    bool IsMuted,
    bool IsDeafened,
    DiscordChannelState? Channel,
    IReadOnlyList<DiscordMemberState> Members,
    string? AppIconId,
    int? InputVolume = null,
    string? ConnectionState = null,
    int? Ping = null)
{
    /// <summary>Estado sin conexión con Discord.</summary>
    public static DiscordVoiceState Disconnected(string status, string? appIconId = null) =>
        new(status, false, false, null, [], appIconId);
}

/// <summary>El canal de voz actual.</summary>
public sealed record DiscordChannelState(string Id, string Name);

/// <summary>Una persona del canal de voz.</summary>
/// <param name="Id">Id de usuario de Discord; se usa en <c>discord.setUserVolume</c>.</param>
/// <param name="Name">Apodo en el servidor o, si no tiene, su nombre.</param>
/// <param name="Volume">Volumen al que la oyes, de 0 a 200 (100 = normal), como en Discord.</param>
/// <param name="IsSpeaking">Está hablando ahora.</param>
/// <param name="IsMuted">Tiene el micrófono silenciado (por sí misma o por el servidor).</param>
/// <param name="IsDeafened">Está ensordecida.</param>
/// <param name="IsSelf">Eres tú.</param>
/// <param name="AvatarId">Foto de perfil en <c>/assets/{id}</c>; null si no tiene o aún no se descargó.</param>
public sealed record DiscordMemberState(
    string Id,
    string Name,
    int Volume,
    bool IsSpeaking,
    bool IsMuted,
    bool IsDeafened,
    bool IsSelf,
    string? AvatarId = null);
