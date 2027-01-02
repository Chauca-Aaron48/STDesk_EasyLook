using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace STDesk.Server.Security;

/// <summary>Un móvil emparejado. Del token solo se guarda su hash, nunca el token en sí.</summary>
internal sealed record PairedDevice(string Id, string Name, DateTimeOffset PairedAt, string TokenHash);

/// <summary>
/// Lista de móviles emparejados, guardada cifrada con DPAPI. Cada móvil tiene su propio token:
/// así se puede quitar el acceso a uno sin volver a emparejar los demás.
/// </summary>
/// <remarks>
/// Solo se guarda el hash SHA-256 del token: quien copie el archivo (y logre descifrarlo) no
/// obtiene tokens válidos. Un hash rápido basta porque el token es aleatorio de 256 bits, no una
/// contraseña que se pueda adivinar.
/// </remarks>
internal sealed class PairedDeviceStore
{
    private const int TokenBytes = 32;

    private static readonly byte[] Entropy = "STDesk.Devices"u8.ToArray();

    private readonly string _path;
    private readonly TimeProvider _timeProvider;
    private readonly Lock _lock = new();
    private List<PairedDevice> _devices;

    public PairedDeviceStore(string path, TimeProvider timeProvider)
    {
        _path = path;
        _timeProvider = timeProvider;
        _devices = Load(path);
    }

    /// <summary>Archivo por defecto: <c>%LOCALAPPDATA%\STDesk\devices.bin</c>.</summary>
    public static string DefaultPath => Path.Combine(ProtectedFile.DataDirectory, "devices.bin");

    public int Count
    {
        get
        {
            lock (_lock)
            {
                return _devices.Count;
            }
        }
    }

    /// <summary>Empareja un móvil nuevo y devuelve su token. Es la única vez que el token existe en claro.</summary>
    public (PairedDevice Device, string Token) Add(string name)
    {
        string token = Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(TokenBytes));
        var device = new PairedDevice(
            Id: Guid.NewGuid().ToString("N"),
            Name: name,
            PairedAt: _timeProvider.GetUtcNow(),
            TokenHash: HashOf(token));

        lock (_lock)
        {
            _devices = [.. _devices, device];
            Save();
        }

        return (device, token);
    }

    /// <summary>El móvil dueño de <paramref name="token"/>, o null si no es de ningún móvil emparejado.</summary>
    public PairedDevice? Authenticate(string token)
    {
        byte[] candidate = Convert.FromBase64String(HashOf(token));
        lock (_lock)
        {
            // Comparación en tiempo constante: no revela cuántos bytes coinciden midiendo lo que tarda.
            return _devices.FirstOrDefault(device =>
                CryptographicOperations.FixedTimeEquals(candidate, Convert.FromBase64String(device.TokenHash)));
        }
    }

    /// <summary>Los móviles emparejados, del más antiguo al más reciente.</summary>
    public IReadOnlyList<PairedDevice> List()
    {
        lock (_lock)
        {
            return [.. _devices.OrderBy(device => device.PairedAt)];
        }
    }

    /// <summary>true si el móvil <paramref name="deviceId"/> sigue emparejado.</summary>
    public bool Contains(string deviceId)
    {
        lock (_lock)
        {
            return _devices.Any(device => device.Id == deviceId);
        }
    }

    /// <summary>
    /// Olvida solo el móvil <paramref name="deviceId"/>; los demás siguen emparejados.
    /// Devuelve false si no estaba. Para cortar también sus conexiones abiertas, usar
    /// <see cref="DeviceRevoker"/>.
    /// </summary>
    public bool Remove(string deviceId)
    {
        lock (_lock)
        {
            List<PairedDevice> remaining = [.. _devices.Where(device => device.Id != deviceId)];
            if (remaining.Count == _devices.Count)
            {
                return false;
            }

            _devices = remaining;
            Save();
            return true;
        }
    }

    /// <summary>Olvida todos los móviles: tendrán que emparejarse de nuevo.</summary>
    public void Clear()
    {
        lock (_lock)
        {
            _devices = [];
            Save();
        }
    }

    private static string HashOf(string token) => Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes(token)));

    private static List<PairedDevice> Load(string path)
    {
        byte[]? json = ProtectedFile.TryRead(path, Entropy);
        if (json is null)
        {
            return [];
        }

        try
        {
            return JsonSerializer.Deserialize<List<PairedDevice>>(json) ?? [];
        }
        catch (JsonException)
        {
            // Archivo dañado: se empieza de cero y habrá que emparejar otra vez.
            return [];
        }
    }

    private void Save() => ProtectedFile.Write(_path, JsonSerializer.SerializeToUtf8Bytes(_devices), Entropy);
}
