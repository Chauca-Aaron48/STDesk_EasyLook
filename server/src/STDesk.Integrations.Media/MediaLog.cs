using Microsoft.Extensions.Logging;

namespace STDesk.Integrations.Media;

/// <summary>
/// Mensajes de log de la integración de media, definidos en un solo lugar.
/// </summary>
/// <remarks>
/// [LoggerMessage] hace que el compilador GENERE el código de cada método (por eso son
/// <c>partial</c> y no tienen cuerpo). Ventajas frente a <c>logger.LogInformation("...")</c>:
///   • no reserva memoria ni formatea texto si ese nivel de log está desactivado;
///   • los mensajes y sus ids quedan catalogados aquí, como un enum de mensajes;
///   • en el código se lee mejor: <c>_logger.NowPlayingChanged(...)</c>.
/// Los ids 1000–1999 están reservados para esta integración.
/// </remarks>
internal static partial class MediaLog
{
    [LoggerMessage(EventId = 1000, Level = LogLevel.Information, Message = "{PlaybackState} {Title} - {Artist} ({SourceApp})")]
    public static partial void NowPlayingChanged(
        this ILogger logger, string playbackState, string title, string artist, string sourceApp);

    [LoggerMessage(EventId = 1001, Level = LogLevel.Information, Message = "Nothing playing")]
    public static partial void NothingPlaying(this ILogger logger);

    [LoggerMessage(EventId = 1002, Level = LogLevel.Warning, Message = "Could not read the current media session")]
    public static partial void MediaSessionReadFailed(this ILogger logger, Exception exception);
}
