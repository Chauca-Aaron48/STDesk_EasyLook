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

    [LoggerMessage(EventId = 2, Level = LogLevel.Information, Message = "Server address: wss://{Address}:{Port}{Path}")]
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

    // ── Seguridad y emparejamiento ───────────────────────────────────────────
    [LoggerMessage(EventId = 500, Level = LogLevel.Information, Message = "{Count} paired device(s). Use the tray icon or run with {PairFlag} to pair another phone")]
    public static partial void PairedDevicesSummary(this ILogger logger, int count, string pairFlag);

    [LoggerMessage(EventId = 501, Level = LogLevel.Information, Message = "Pairing mode: scan the QR code with the STDesk app (it expires in {Minutes} min)")]
    public static partial void PairingStarted(this ILogger logger, int minutes);

    [LoggerMessage(EventId = 502, Level = LogLevel.Information, Message = "Pairing code expired; showing a new one")]
    public static partial void PairingCodeExpired(this ILogger logger);

    [LoggerMessage(EventId = 503, Level = LogLevel.Information, Message = "Paired device {DeviceName} from {RemoteAddress}")]
    public static partial void DevicePaired(this ILogger logger, string deviceName, string remoteAddress);

    [LoggerMessage(EventId = 504, Level = LogLevel.Warning, Message = "Rejected pairing attempt from {RemoteAddress}: invalid or expired code")]
    public static partial void PairingRejected(this ILogger logger, string remoteAddress);

    [LoggerMessage(EventId = 505, Level = LogLevel.Warning, Message = "Rejected unauthenticated request from {RemoteAddress} to {Path}")]
    public static partial void UnauthenticatedRequestRejected(this ILogger logger, string remoteAddress, string path);

    [LoggerMessage(EventId = 506, Level = LogLevel.Information, Message = "Forgot all paired devices")]
    public static partial void PairedDevicesForgotten(this ILogger logger);

    [LoggerMessage(EventId = 507, Level = LogLevel.Information, Message = "Pairing window open: scan the QR code with the STDesk app (it expires in {Minutes} min)")]
    public static partial void PairingWindowShown(this ILogger logger, int minutes);

    [LoggerMessage(EventId = 508, Level = LogLevel.Information, Message = "Pairing window closed; use the tray icon or run with {PairFlag} to pair a phone later")]
    public static partial void PairingWindowClosed(this ILogger logger, string pairFlag);

    [LoggerMessage(EventId = 509, Level = LogLevel.Warning, Message = "Could not open the pairing window ({Reason}); showing the QR code in the console")]
    public static partial void PairingWindowUnavailable(this ILogger logger, string reason);

    // ── Segundo plano (600-699) ────────────────────────────────────────────────

    [LoggerMessage(EventId = 600, Level = LogLevel.Warning, Message = "Could not show the tray icon ({Reason}); STDesk keeps running without it")]
    public static partial void TrayIconUnavailable(this ILogger logger, string reason);

    [LoggerMessage(EventId = 601, Level = LogLevel.Information, Message = "Another STDesk process sent: {Command}")]
    public static partial void InstanceCommandReceived(this ILogger logger, string command);

    [LoggerMessage(EventId = 602, Level = LogLevel.Warning, Message = "Could not listen for other STDesk processes ({Reason}); commands such as --olvidar-dispositivo will not reach this server")]
    public static partial void InstanceChannelUnavailable(this ILogger logger, string reason);

    [LoggerMessage(EventId = 603, Level = LogLevel.Warning, Message = "Rejected a message from another STDesk process: {Reason}")]
    public static partial void InstanceRequestRejected(this ILogger logger, string reason);

    [LoggerMessage(EventId = 604, Level = LogLevel.Information, Message = "Start with Windows {State}")]
    public static partial void StartWithWindowsChanged(this ILogger logger, string state);

    [LoggerMessage(EventId = 605, Level = LogLevel.Information, Message = "Exit requested from the tray icon")]
    public static partial void ExitRequestedFromTray(this ILogger logger);
}
