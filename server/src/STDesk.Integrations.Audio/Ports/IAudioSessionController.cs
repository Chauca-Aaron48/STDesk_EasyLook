namespace STDesk.Integrations.Audio.Ports;

/// <summary>
/// Puerto: volumen por aplicación (el mezclador de volumen de Windows).
/// </summary>
/// <remarks>
/// Es un puerto distinto de <see cref="IVolumeController"/> porque son capacidades distintas:
/// aquel cambia el volumen GENERAL con teclas (y Windows muestra su indicador); este lee y fija
/// el volumen exacto de CADA app.
/// </remarks>
public interface IAudioSessionController
{
    /// <summary>Las apps que tienen sesión de audio, una entrada por app.</summary>
    Task<IReadOnlyList<AudioSessionInfo>> GetSessionsAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Fija el volumen (0–100) de todas las sesiones de una app. <c>app</c> es el nombre exacto,
    /// tal como lo devuelve <see cref="GetSessionsAsync"/>.
    /// </summary>
    /// <returns>false si la app ya no tiene sesiones (p. ej. se cerró justo antes).</returns>
    Task<bool> SetVolumeAsync(string app, int level, CancellationToken cancellationToken);

    /// <summary>Silencia o activa todas las sesiones de una app.</summary>
    /// <returns>false si la app ya no tiene sesiones.</returns>
    Task<bool> SetMuteAsync(string app, bool isMuted, CancellationToken cancellationToken);
}
