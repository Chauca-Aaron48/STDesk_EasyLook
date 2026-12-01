using Microsoft.Extensions.Logging;

namespace STDesk.Integrations.Audio;

/// <summary>
/// Mensajes de log de la integración de audio (ver MediaLog.cs para el porqué de [LoggerMessage]).
/// Los ids 2000–2999 están reservados para esta integración.
/// </summary>
internal static partial class AudioLog
{
    [LoggerMessage(EventId = 2000, Level = LogLevel.Warning, Message = "Could not read the audio sessions")]
    public static partial void AudioSessionReadFailed(this ILogger logger, Exception exception);
}
