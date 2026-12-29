namespace STDesk.Integrations.Discord.Ports;

/// <summary>Puerto: descarga la foto de perfil de una persona de Discord.</summary>
public interface IDiscordAvatarDownloader
{
    /// <summary>
    /// Descarga la foto. null si no se pudo (sin internet, Discord no responde...): entonces el
    /// teléfono muestra la inicial.
    /// </summary>
    /// <param name="userId">Id de usuario de Discord.</param>
    /// <param name="avatarHash">Campo <c>avatar</c> del usuario, tal como lo da Discord.</param>
    /// <param name="cancellationToken">Se cancela al cerrar el servidor.</param>
    Task<IconImage?> DownloadAsync(string userId, string avatarHash, CancellationToken cancellationToken);
}
