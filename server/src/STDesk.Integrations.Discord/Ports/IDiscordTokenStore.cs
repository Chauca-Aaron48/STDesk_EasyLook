namespace STDesk.Integrations.Discord.Ports;

/// <summary>
/// Puerto: guarda el token entre ejecuciones, para no pedir la autorización en Discord cada vez
/// que arranca el servidor.
/// </summary>
public interface IDiscordTokenStore
{
    DiscordTokens? Load();

    void Save(DiscordTokens tokens);

    void Clear();
}
