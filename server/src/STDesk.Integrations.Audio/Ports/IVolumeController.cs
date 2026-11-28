namespace STDesk.Integrations.Audio.Ports;

/// <summary>Puerto: control del volumen del sistema.</summary>
/// <remarks>
/// Los métodos son asíncronos aunque el adaptador actual (teclas) sea instantáneo: el futuro
/// adaptador de Core Audio (volumen exacto, volumen por aplicación) sí hará operaciones
/// asíncronas, y así se podrá cambiar sin modificar esta interfaz ni la integración.
/// </remarks>
public interface IVolumeController
{
    Task VolumeUpAsync(CancellationToken cancellationToken);

    Task VolumeDownAsync(CancellationToken cancellationToken);

    Task ToggleMuteAsync(CancellationToken cancellationToken);
}
