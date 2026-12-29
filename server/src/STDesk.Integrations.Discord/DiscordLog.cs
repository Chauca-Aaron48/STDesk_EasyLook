using Microsoft.Extensions.Logging;

namespace STDesk.Integrations.Discord;

/// <summary>Mensajes de log de la integración de Discord. Ids 4000–4999.</summary>
internal static partial class DiscordLog
{
    [LoggerMessage(EventId = 4000, Level = LogLevel.Warning,
        Message = "Discord is not configured: add your ClientId and ClientSecret to the \"Discord\" section of appsettings.Local.json")]
    public static partial void NotConfigured(this ILogger logger);

    [LoggerMessage(EventId = 4001, Level = LogLevel.Information, Message = "Connected to Discord as {UserName}")]
    public static partial void Connected(this ILogger logger, string userName);

    [LoggerMessage(EventId = 4002, Level = LogLevel.Information, Message = "Disconnected from Discord")]
    public static partial void Disconnected(this ILogger logger);

    [LoggerMessage(EventId = 4003, Level = LogLevel.Information, Message = "Accept the STDesk authorization window in Discord on this PC")]
    public static partial void WaitingAuthorization(this ILogger logger);

    [LoggerMessage(EventId = 4004, Level = LogLevel.Warning, Message = "Discord authorization was declined or timed out: {Reason}")]
    public static partial void AuthorizationDeclined(this ILogger logger, string reason);

    [LoggerMessage(EventId = 4005, Level = LogLevel.Warning,
        Message = "Discord rejected the token request. Check the ClientSecret and that {RedirectUri} is a redirect URI of your Discord application: {Reason}")]
    public static partial void TokenRequestFailed(this ILogger logger, string redirectUri, string reason);

    [LoggerMessage(EventId = 4006, Level = LogLevel.Warning, Message = "Lost the connection with Discord")]
    public static partial void ConnectionLost(this ILogger logger, Exception exception);

    [LoggerMessage(EventId = 4007, Level = LogLevel.Information, Message = "Joined voice channel {ChannelName}")]
    public static partial void JoinedChannel(this ILogger logger, string channelName);

    [LoggerMessage(EventId = 4008, Level = LogLevel.Information, Message = "Left the voice channel")]
    public static partial void LeftChannel(this ILogger logger);

    [LoggerMessage(EventId = 4009, Level = LogLevel.Warning, Message = "Could not download a Discord profile picture: {Reason}")]
    public static partial void AvatarDownloadFailed(this ILogger logger, string reason);
}
