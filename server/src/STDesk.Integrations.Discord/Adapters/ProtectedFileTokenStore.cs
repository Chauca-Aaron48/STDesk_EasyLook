using System.Security.Cryptography;
using System.Text.Json;
using STDesk.Integrations.Discord.Ports;

namespace STDesk.Integrations.Discord.Adapters;

/// <summary>
/// Guarda el token de Discord en <c>%LOCALAPPDATA%\STDesk\discord-token.bin</c>, cifrado con la
/// cuenta de Windows (DPAPI): solo el mismo usuario en el mismo PC puede leerlo.
/// </summary>
internal sealed class ProtectedFileTokenStore : IDiscordTokenStore
{
    private static readonly byte[] Entropy = "STDesk.Discord"u8.ToArray();

    private readonly string _path = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "STDesk", "discord-token.bin");

    public DiscordTokens? Load()
    {
        try
        {
            if (!File.Exists(_path))
            {
                return null;
            }

            byte[] json = ProtectedData.Unprotect(File.ReadAllBytes(_path), Entropy, DataProtectionScope.CurrentUser);
            return JsonSerializer.Deserialize<DiscordTokens>(json);
        }
        catch (Exception exception) when (exception is CryptographicException or JsonException or IOException)
        {
            // Archivo dañado o de otro usuario: se pedirá autorización de nuevo.
            return null;
        }
    }

    public void Save(DiscordTokens tokens)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
        byte[] json = JsonSerializer.SerializeToUtf8Bytes(tokens);
        File.WriteAllBytes(_path, ProtectedData.Protect(json, Entropy, DataProtectionScope.CurrentUser));
    }

    public void Clear()
    {
        try
        {
            File.Delete(_path);
        }
        catch (IOException)
        {
            // Si no se puede borrar, se sobrescribirá con el próximo token.
        }
    }
}
