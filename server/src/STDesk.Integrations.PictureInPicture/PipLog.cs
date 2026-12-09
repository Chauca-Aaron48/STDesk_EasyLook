using Microsoft.Extensions.Logging;

namespace STDesk.Integrations.PictureInPicture;

/// <summary>Mensajes de log de la integración de imagen en imagen. Ids 3000–3999.</summary>
internal static partial class PipLog
{
    [LoggerMessage(EventId = 3000, Level = LogLevel.Information, Message = "Picture in picture opened in {SourceApp}: {Title} ({Width}x{Height})")]
    public static partial void WindowOpened(this ILogger logger, string sourceApp, string title, int width, int height);

    [LoggerMessage(EventId = 3001, Level = LogLevel.Information, Message = "Picture in picture closed")]
    public static partial void WindowClosed(this ILogger logger);

    [LoggerMessage(EventId = 3002, Level = LogLevel.Warning, Message = "Could not look for the picture in picture window")]
    public static partial void WindowSearchFailed(this ILogger logger, Exception exception);

    [LoggerMessage(EventId = 3003, Level = LogLevel.Information, Message = "Streaming the picture in picture window of {SourceApp}")]
    public static partial void CaptureStarted(this ILogger logger, string sourceApp);

    [LoggerMessage(EventId = 3004, Level = LogLevel.Information, Message = "Stopped streaming the picture in picture window of {SourceApp}")]
    public static partial void CaptureEnded(this ILogger logger, string sourceApp);

    [LoggerMessage(EventId = 3005, Level = LogLevel.Information, Message = "A phone asked for the picture in picture video, but no window is open")]
    public static partial void NoWindowToCapture(this ILogger logger);

    [LoggerMessage(EventId = 3006, Level = LogLevel.Warning, Message = "Could not encode a frame of the picture in picture window")]
    public static partial void FrameEncodeFailed(this ILogger logger, Exception exception);
}
