using System.Security.Cryptography;

namespace STDesk.Server.Security;

/// <summary>
/// Lee y escribe archivos cifrados con la cuenta de Windows (DPAPI): solo el mismo usuario en el
/// mismo PC puede descifrarlos. Es lo que usan el certificado y la lista de móviles emparejados.
/// </summary>
internal static class ProtectedFile
{
    /// <summary>Carpeta de datos de STDesk: <c>%LOCALAPPDATA%\STDesk</c>.</summary>
    public static string DataDirectory { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "STDesk");

    /// <summary>Contenido descifrado, o null si el archivo no existe, está dañado o es de otro usuario.</summary>
    public static byte[]? TryRead(string path, byte[] entropy)
    {
        try
        {
            return File.Exists(path)
                ? ProtectedData.Unprotect(File.ReadAllBytes(path), entropy, DataProtectionScope.CurrentUser)
                : null;
        }
        catch (Exception exception) when (exception is CryptographicException or IOException)
        {
            return null;
        }
    }

    public static void Write(string path, byte[] content, byte[] entropy)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllBytes(path, ProtectedData.Protect(content, entropy, DataProtectionScope.CurrentUser));
    }
}
