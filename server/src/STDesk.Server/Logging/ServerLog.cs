using System.Net;

namespace STDesk.Server.Logging;

/// <summary>
/// Mensajes de log del servidor, definidos en un solo lugar.
/// </summary>
/// <remarks>
/// [LoggerMessage] hace que el compilador GENERE el código de cada método (por eso son
/// <c>partial</c> y no tienen cuerpo). No reserva memoria ni formatea texto si el nivel de log
/// está desactivado, y deja todos los mensajes catalogados con un id, como un enum.
/// Los ids 1–999 están reservados para el servidor; cada integración usa su propio rango.
/// </remarks>
internal static partial class ServerLog
{
    // ── Arranque ─────────────────────────────────────────────────────────────
    [LoggerMessage(EventId = 1, Level = LogLevel.Information, Message = "STDesk server listening on port {Port}")]
    public static partial void ServerListening(this ILogger logger, int port);

    [LoggerMessage(EventId = 2, Level = LogLevel.Information, Message = "Connect your phone to ws://{Address}:{Port}{Path}")]
    public static partial void ConnectionHint(this ILogger logger, IPAddress address, int port, string path);

    // ── Integraciones ────────────────────────────────────────────────────────
    [LoggerMessage(EventId = 100, Level = LogLevel.Information, Message = "Loaded integration {IntegrationId} ({ActionCount} actions)")]
    public static partial void IntegrationLoaded(this ILogger logger, string integrationId, int actionCount);

    [LoggerMessage(EventId = 101, Level = LogLevel.Error, Message = "Integration {IntegrationId} crashed; restarting in {RestartDelay}")]
    public static partial void IntegrationCrashed(this ILogger logger, Exception exception, string integrationId, TimeSpan restartDelay);

    // ── Clientes ─────────────────────────────────────────────────────────────
    [LoggerMessage(EventId = 200, Level = LogLevel.Information, Message = "Client connected from {RemoteAddress}")]
    public static partial void ClientConnected(this ILogger logger, string remoteAddress);

    [LoggerMessage(EventId = 201, Level = LogLevel.Information, Message = "Client {RemoteAddress} disconnected")]
    public static partial void ClientDisconnected(this ILogger logger, string remoteAddress);

    [LoggerMessage(EventId = 202, Level = LogLevel.Warning, Message = "Client {RemoteAddress} sent an oversized message")]
    public static partial void OversizedMessage(this ILogger logger, string remoteAddress);

    // ── Acciones ─────────────────────────────────────────────────────────────
    [LoggerMessage(EventId = 300, Level = LogLevel.Information, Message = "{RemoteAddress} invoked {ActionId}")]
    public static partial void ActionInvoked(this ILogger logger, string remoteAddress, string actionId);

    [LoggerMessage(EventId = 301, Level = LogLevel.Warning, Message = "Action {ActionId} rejected: {Error}")]
    public static partial void ActionRejected(this ILogger logger, string actionId, string? error);

    [LoggerMessage(EventId = 302, Level = LogLevel.Error, Message = "Action {ActionId} failed")]
    public static partial void ActionFailed(this ILogger logger, Exception exception, string actionId);

    // ── Vídeo ────────────────────────────────────────────────────────────────
    [LoggerMessage(EventId = 400, Level = LogLevel.Information, Message = "{RemoteAddress} opened video {SourceId}")]
    public static partial void VideoClientConnected(this ILogger logger, string remoteAddress, string sourceId);

    [LoggerMessage(EventId = 401, Level = LogLevel.Information, Message = "{RemoteAddress} closed video {SourceId}")]
    public static partial void VideoClientDisconnected(this ILogger logger, string remoteAddress, string sourceId);
}
