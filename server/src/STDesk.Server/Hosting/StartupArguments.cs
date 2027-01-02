namespace STDesk.Server.Hosting;

/// <summary>
/// Opciones propias de STDesk en la línea de comandos (<c>dotnet run -- --emparejar</c>).
/// </summary>
/// <remarks>
/// Se quitan antes de pasar los argumentos a ASP.NET Core: este trataría <c>--emparejar</c>
/// como una clave de configuración y se comería el argumento siguiente como su valor.
/// </remarks>
internal sealed record StartupArguments(bool ForcePairing, bool ForgetDevices, string[] Remaining)
{
    public const string PairFlag = "--emparejar";
    public const string ForgetDevicesFlag = "--olvidar-dispositivos";

    public static StartupArguments Parse(string[] args)
    {
        bool forcePairing = false;
        bool forgetDevices = false;
        var remaining = new List<string>();

        foreach (string arg in args)
        {
            if (string.Equals(arg, PairFlag, StringComparison.OrdinalIgnoreCase))
            {
                forcePairing = true;
            }
            else if (string.Equals(arg, ForgetDevicesFlag, StringComparison.OrdinalIgnoreCase))
            {
                forgetDevices = true;
            }
            else
            {
                remaining.Add(arg);
            }
        }

        return new StartupArguments(forcePairing, forgetDevices, [.. remaining]);
    }
}
