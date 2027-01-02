using Microsoft.Win32;

namespace STDesk.Server.Hosting;

/// <summary>Los valores de la clave <c>Run</c> del usuario (lo que Windows abre al iniciar sesión).</summary>
internal interface IRunKey
{
    string? GetValue(string name);

    void SetValue(string name, string value);

    void DeleteValue(string name);
}

/// <summary>
/// <c>HKCU\Software\Microsoft\Windows\CurrentVersion\Run</c>: arranque al iniciar sesión, solo para
/// este usuario y sin permisos de administrador. Es lo que muestra el Administrador de tareas en
/// "Aplicaciones de inicio".
/// </summary>
internal sealed class RegistryRunKey : IRunKey
{
    private const string KeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";

    public string? GetValue(string name)
    {
        using RegistryKey? key = Registry.CurrentUser.OpenSubKey(KeyPath);
        return key?.GetValue(name) as string;
    }

    public void SetValue(string name, string value)
    {
        using RegistryKey key = Registry.CurrentUser.CreateSubKey(KeyPath);
        key.SetValue(name, value, RegistryValueKind.String);
    }

    public void DeleteValue(string name)
    {
        using RegistryKey? key = Registry.CurrentUser.OpenSubKey(KeyPath, writable: true);
        key?.DeleteValue(name, throwOnMissingValue: false);
    }
}

/// <summary>
/// "Iniciar con Windows": que STDesk arranque solo al iniciar sesión (no es un servicio: necesita
/// el escritorio para el icono y la ventana del QR). Está desactivado hasta que el usuario lo
/// marca en el menú del icono.
/// </summary>
internal sealed class StartupRegistration
{
    /// <summary>Nombre del valor en la clave <c>Run</c>.</summary>
    public const string ValueName = "STDesk";

    private readonly IRunKey _runKey;
    private readonly string? _executablePath;

    /// <param name="runKey">La clave <c>Run</c> (en los tests, una falsa).</param>
    /// <param name="executablePath">El <c>.exe</c> que se arrancará, o null si no existe (p. ej. con <c>dotnet STDesk.Server.dll</c>).</param>
    public StartupRegistration(IRunKey runKey, string? executablePath)
    {
        _runKey = runKey;
        _executablePath = executablePath;
    }

    /// <summary>El <c>.exe</c> junto al programa, o null si no está.</summary>
    public static string? DefaultExecutablePath
    {
        get
        {
            string path = Path.Combine(AppContext.BaseDirectory, "STDesk.Server.exe");
            return File.Exists(path) ? path : null;
        }
    }

    /// <summary>false si no hay <c>.exe</c> que registrar: la opción se muestra desactivada.</summary>
    public bool IsAvailable => _executablePath is not null;

    public bool IsEnabled => _runKey.GetValue(ValueName) is not null;

    /// <summary>Lo que se guarda en el registro: la ruta entre comillas (puede tener espacios).</summary>
    public string? Command => _executablePath is null ? null : $"\"{_executablePath}\"";

    public void SetEnabled(bool enabled)
    {
        if (!enabled)
        {
            _runKey.DeleteValue(ValueName);
        }
        else if (Command is not null)
        {
            _runKey.SetValue(ValueName, Command);
        }
    }

    /// <summary>
    /// Si está activado pero apunta a otra ruta (el programa se movió o se actualizó en otra
    /// carpeta), lo corrige para que arranque esta copia.
    /// </summary>
    public void UpdatePathIfMoved()
    {
        string? current = _runKey.GetValue(ValueName);
        if (current is not null && Command is not null && !string.Equals(current, Command, StringComparison.OrdinalIgnoreCase))
        {
            _runKey.SetValue(ValueName, Command);
        }
    }
}
