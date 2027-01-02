using STDesk.Server.Logging;

namespace STDesk.Server.Security;

/// <summary>
/// La "puerta" del servidor: toda petición necesita el token de un móvil emparejado
/// (<c>Authorization: Bearer &lt;token&gt;</c>), salvo las de <see cref="IsPublic"/>.
/// </summary>
/// <remarks>
/// Va delante de todos los endpoints (<c>/ws</c>, <c>/video/{id}</c>, <c>/assets/{id}</c>), así
/// que una integración nueva queda protegida sin hacer nada. Sin token válido responde 401 y la
/// conexión no llega a abrirse. De paso bloquea las páginas web maliciosas: el navegador no deja
/// que una página añada la cabecera Authorization a un WebSocket.
/// </remarks>
internal sealed class DeviceAuthenticationMiddleware
{
    private const string BearerPrefix = "Bearer ";
    private const string DeviceItemKey = "STDesk.PairedDevice";

    private readonly RequestDelegate _next;
    private readonly PairedDeviceStore _devices;
    private readonly DeviceConnections _connections;
    private readonly ILogger<DeviceAuthenticationMiddleware> _logger;

    public DeviceAuthenticationMiddleware(
        RequestDelegate next,
        PairedDeviceStore devices,
        DeviceConnections connections,
        ILogger<DeviceAuthenticationMiddleware> logger)
    {
        _next = next;
        _devices = devices;
        _connections = connections;
        _logger = logger;
    }

    /// <summary>
    /// Único punto que decide qué rutas no piden token: el diagnóstico (<c>/</c>) y el
    /// emparejamiento (<c>/pair</c>), que se protege con su código de un solo uso.
    /// </summary>
    public static bool IsPublic(PathString path) =>
        path == "/" || path.Equals(PairingEndpoint.Path, StringComparison.OrdinalIgnoreCase);

    /// <summary>El móvil que hizo la petición (null en las rutas públicas).</summary>
    public static PairedDevice? DeviceOf(HttpContext context) =>
        context.Items.TryGetValue(DeviceItemKey, out object? device) ? device as PairedDevice : null;

    public async Task InvokeAsync(HttpContext context)
    {
        if (IsPublic(context.Request.Path))
        {
            await _next(context);
            return;
        }

        string? token = TokenOf(context.Request);
        PairedDevice? device = token is null ? null : _devices.Authenticate(token);
        if (device is null)
        {
            Reject(context);
            return;
        }

        // Se apunta la petición para poder cortarla si se revoca el móvil mientras sigue abierta
        // (un WebSocket puede durar horas). Después se vuelve a comprobar el móvil: si lo han
        // revocado entre Authenticate y Register, DeviceRevoker ya no vería esta petición.
        using IDisposable registration = _connections.Register(device.Id, context.Abort);
        if (!_devices.Contains(device.Id))
        {
            Reject(context);
            return;
        }

        context.Items[DeviceItemKey] = device;
        await _next(context);
    }

    private void Reject(HttpContext context)
    {
        _logger.UnauthenticatedRequestRejected(RemoteAddress.Of(context), context.Request.Path);
        context.Response.StatusCode = StatusCodes.Status401Unauthorized;
        context.Response.Headers.WWWAuthenticate = "Bearer";
    }

    private static string? TokenOf(HttpRequest request)
    {
        string? header = request.Headers.Authorization;
        if (header is null || !header.StartsWith(BearerPrefix, StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        string token = header[BearerPrefix.Length..].Trim();
        return token.Length == 0 ? null : token;
    }
}
