namespace STDesk.Integrations.Audio.Ports;

/// <summary>Puerto: control del volumen GENERAL del sistema.</summary>
/// <remarks>
/// Los métodos son asíncronos aunque el adaptador actual (teclas) sea instantáneo, para poder
/// cambiarlo por otro que sí haga operaciones asíncronas sin modificar esta interfaz.
/// El volumen de cada app es otro puerto: <see cref="IAudioSessionController"/>.
/// </remarks>
public interface IVolumeController
{
    Task VolumeUpAsync(CancellationToken cancellationToken);

    Task VolumeDownAsync(CancellationToken cancellationToken);

    Task ToggleMuteAsync(CancellationToken cancellationToken);
}
