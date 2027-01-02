using STDesk.Server.Logging;

namespace STDesk.Server.Security;

/// <summary>Lo que envía el móvil a <c>POST /pair</c>: el código del QR y su nombre.</summary>
internal sealed record PairRequest(string? Code, string? DeviceName);

/// <summary>Respuesta a un emparejamiento correcto: el token que el móvil usará siempre.</summary>
internal sealed record PairResponse(string DeviceId, string Token);

internal sealed record PairError(string Error);

/// <summary>
/// <c>POST /pair</c>: cambia el código de un solo uso del QR por un token propio del móvil.
/// Es la única ruta (aparte del diagnóstico) que no pide token.
/// </summary>
internal sealed class PairingEndpoint
{
    public const string Path = "/pair";

    /// <summary>Nombre más largo que se guarda; evita llenar el archivo o el log con basura.</summary>
    public const int MaxDeviceNameLength = 64;

    private const string DefaultDeviceName = "Android";

    private readonly PairingSession _session;
    private readonly PairedDeviceStore _devices;
    private readonly ILogger<PairingEndpoint> _logger;

    public PairingEndpoint(PairingSession session, PairedDeviceStore devices, ILogger<PairingEndpoint> logger)
    {
        _session = session;
        _devices = devices;
        _logger = logger;
    }

    public IResult Handle(PairRequest? request, string remoteAddress)
    {
        if (string.IsNullOrWhiteSpace(request?.Code))
        {
            return TypedResults.BadRequest(new PairError("Missing pairing code."));
        }

        if (!_session.TryConsume(request.Code))
        {
            _logger.PairingRejected(remoteAddress);
            return TypedResults.Json(
                new PairError("Invalid or expired pairing code."), statusCode: StatusCodes.Status403Forbidden);
        }

        (PairedDevice device, string token) = _devices.Add(CleanName(request.DeviceName));
        _logger.DevicePaired(device.Name, remoteAddress);
        _session.ReportPaired(device.Name);
        return TypedResults.Ok(new PairResponse(device.Id, token));
    }

    /// <summary>Quita caracteres de control (saltos de línea que falsearían el log) y recorta.</summary>
    public static string CleanName(string? name)
    {
        string clean = new string([.. (name ?? string.Empty).Where(character => !char.IsControl(character))]).Trim();
        if (clean.Length > MaxDeviceNameLength)
        {
            clean = clean[..MaxDeviceNameLength].TrimEnd();
        }

        return clean.Length == 0 ? DefaultDeviceName : clean;
    }
}
