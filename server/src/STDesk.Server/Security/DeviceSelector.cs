namespace STDesk.Server.Security;

/// <summary>
/// Busca un móvil emparejado por lo que escribe el usuario en <c>--olvidar-dispositivo</c>: su
/// nombre ("Pixel 8"), su id completo o el principio del id (el "id corto" de
/// <c>--dispositivos</c>).
/// </summary>
internal static class DeviceSelector
{
    /// <summary>Caracteres del id que se muestran en la lista: de sobra para distinguir móviles.</summary>
    public const int ShortIdLength = 8;

    /// <summary>Con menos caracteres, un trozo de id se parecería a demasiados móviles.</summary>
    private const int MinIdPrefixLength = 4;

    /// <summary>Id corto para mostrar: los primeros <see cref="ShortIdLength"/> caracteres.</summary>
    public static string ShortId(PairedDevice device) => device.Id[..Math.Min(ShortIdLength, device.Id.Length)];

    /// <summary>
    /// Los móviles que encajan con <paramref name="query"/>. Se prueba en este orden y se para en
    /// la primera regla que encuentra algo: id completo, nombre exacto (sin distinguir mayúsculas)
    /// y principio del id. Más de uno significa que es ambiguo: no se debe borrar ninguno.
    /// </summary>
    public static IReadOnlyList<PairedDevice> Find(IReadOnlyList<PairedDevice> devices, string query)
    {
        string trimmed = query.Trim();
        if (trimmed.Length == 0)
        {
            return [];
        }

        PairedDevice? byId = devices.FirstOrDefault(device => string.Equals(device.Id, trimmed, StringComparison.OrdinalIgnoreCase));
        if (byId is not null)
        {
            return [byId];
        }

        List<PairedDevice> byName = [.. devices.Where(device => string.Equals(device.Name.Trim(), trimmed, StringComparison.OrdinalIgnoreCase))];
        if (byName.Count > 0 || trimmed.Length < MinIdPrefixLength)
        {
            return byName;
        }

        return [.. devices.Where(device => device.Id.StartsWith(trimmed, StringComparison.OrdinalIgnoreCase))];
    }
}
