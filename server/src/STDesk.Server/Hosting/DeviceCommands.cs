using System.Globalization;
using STDesk.Server.Security;

namespace STDesk.Server.Hosting;

/// <summary>
/// <c>--dispositivos</c> y <c>--olvidar-dispositivo</c>: ver los móviles emparejados y quitar
/// uno sin tocar los demás. Escriben en <see cref="TextWriter"/> para poder probarlos.
/// </summary>
internal static class DeviceCommands
{
    /// <summary>La lista de móviles con su id corto, que es lo que acepta <c>--olvidar-dispositivo</c>.</summary>
    public static void PrintList(IReadOnlyList<PairedDevice> devices, TextWriter output)
    {
        if (devices.Count == 0)
        {
            output.WriteLine($"No paired devices. Run with {StartupArguments.PairFlag} to pair a phone.");
            return;
        }

        output.WriteLine($"{devices.Count} paired device(s):");
        WriteDevices(devices, output);
        output.WriteLine($"Forget one with: {StartupArguments.ForgetDeviceFlag} <name or id>");
    }

    /// <summary>
    /// Olvida el móvil de <paramref name="query"/> (nombre o id) y corta sus conexiones. Si no
    /// hay ninguno o hay varios que encajan, no borra nada y devuelve false.
    /// </summary>
    public static bool ForgetOne(PairedDeviceStore store, DeviceRevoker revoker, string query, TextWriter output)
    {
        IReadOnlyList<PairedDevice> devices = store.List();
        IReadOnlyList<PairedDevice> matches = DeviceSelector.Find(devices, query);

        switch (matches.Count)
        {
            case 0:
                output.WriteLine($"No paired device matches \"{query}\". Nothing was forgotten.");
                PrintList(devices, output);
                return false;

            case > 1:
                output.WriteLine($"\"{query}\" matches {matches.Count} devices. Nothing was forgotten; use the id instead:");
                WriteDevices(matches, output);
                return false;
        }

        PairedDevice device = matches[0];
        revoker.Revoke(device.Id);
        output.WriteLine(
            $"Forgot {device.Name} ({DeviceSelector.ShortId(device)}). " +
            $"{store.Count} other device(s) stay paired.");
        return true;
    }

    private static void WriteDevices(IReadOnlyList<PairedDevice> devices, TextWriter output)
    {
        int nameWidth = devices.Max(device => device.Name.Length);
        foreach (PairedDevice device in devices)
        {
            string pairedAt = device.PairedAt.ToLocalTime().ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);
            output.WriteLine($"  {DeviceSelector.ShortId(device)}  {device.Name.PadRight(nameWidth)}  paired {pairedAt}");
        }
    }
}
