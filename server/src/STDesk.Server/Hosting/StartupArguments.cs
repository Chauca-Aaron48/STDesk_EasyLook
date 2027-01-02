namespace STDesk.Server.Hosting;

/// <summary>
/// Opciones propias de STDesk en la línea de comandos (<c>dotnet run -- --emparejar</c>).
/// </summary>
/// <param name="ForcePairing"><c>--emparejar</c>: mostrar el QR aunque ya haya móviles.</param>
/// <param name="ForgetDevices"><c>--olvidar-dispositivos</c>: olvidar todos los móviles.</param>
/// <param name="ListDevices"><c>--dispositivos</c>: mostrar los móviles emparejados y salir.</param>
/// <param name="ForgetDevice"><c>--olvidar-dispositivo &lt;nombre|id&gt;</c>: olvidar solo ese móvil.</param>
/// <param name="Error">Por qué no se entienden los argumentos, o null si están bien.</param>
/// <param name="Remaining">Lo que no es de STDesk, para ASP.NET Core.</param>
/// <remarks>
/// Se quitan antes de pasar los argumentos a ASP.NET Core: este trataría <c>--emparejar</c>
/// como una clave de configuración y se comería el argumento siguiente como su valor.
/// </remarks>
internal sealed record StartupArguments(
    bool ForcePairing,
    bool ForgetDevices,
    bool ListDevices,
    string? ForgetDevice,
    string? Error,
    string[] Remaining)
{
    public const string PairFlag = "--emparejar";
    public const string ForgetDevicesFlag = "--olvidar-dispositivos";
    public const string ListDevicesFlag = "--dispositivos";
    public const string ForgetDeviceFlag = "--olvidar-dispositivo";

    public static StartupArguments Parse(string[] args)
    {
        bool forcePairing = false;
        bool forgetDevices = false;
        bool listDevices = false;
        string? forgetDevice = null;
        string? error = null;
        var remaining = new List<string>();

        for (int index = 0; index < args.Length; index++)
        {
            string arg = args[index];
            if (Is(arg, PairFlag))
            {
                forcePairing = true;
            }
            else if (Is(arg, ForgetDevicesFlag))
            {
                forgetDevices = true;
            }
            else if (Is(arg, ListDevicesFlag))
            {
                listDevices = true;
            }
            else if (Is(arg, ForgetDeviceFlag))
            {
                // El valor es el argumento siguiente; nunca otra opción ("--urls").
                string? value = index + 1 < args.Length ? args[index + 1] : null;
                if (string.IsNullOrWhiteSpace(value) || value.StartsWith("--", StringComparison.Ordinal))
                {
                    error = $"{ForgetDeviceFlag} needs the name or id of a device (see {ListDevicesFlag}).";
                }
                else
                {
                    forgetDevice = value;
                    index++;
                }
            }
            else
            {
                remaining.Add(arg);
            }
        }

        return new StartupArguments(forcePairing, forgetDevices, listDevices, forgetDevice, error, [.. remaining]);
    }

    private static bool Is(string arg, string flag) => string.Equals(arg, flag, StringComparison.OrdinalIgnoreCase);
}
