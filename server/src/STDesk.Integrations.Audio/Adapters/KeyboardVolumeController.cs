using STDesk.Integrations.Audio.Ports;
using STDesk.Platform.Windows.Input;

namespace STDesk.Integrations.Audio.Adapters;

/// <summary>
/// Adaptador que controla el volumen simulando las teclas multimedia de volumen.
/// </summary>
/// <remarks>
/// Ventaja: Windows muestra su propio indicador de volumen, igual que con un teclado real.
/// Limitación: solo sube/baja en pasos de 2 %; no puede leer ni fijar un nivel exacto.
/// Ese caso lo cubrirá un futuro <c>CoreAudioVolumeController</c> que implemente la misma interfaz.
/// </remarks>
internal sealed class KeyboardVolumeController : IVolumeController
{
    private readonly IKeyboardSimulator _keyboard;

    public KeyboardVolumeController(IKeyboardSimulator keyboard)
    {
        _keyboard = keyboard;
    }

    public Task VolumeUpAsync(CancellationToken cancellationToken) => Press(VirtualKey.VolumeUp);

    public Task VolumeDownAsync(CancellationToken cancellationToken) => Press(VirtualKey.VolumeDown);

    public Task ToggleMuteAsync(CancellationToken cancellationToken) => Press(VirtualKey.VolumeMute);

    private Task Press(VirtualKey key)
    {
        _keyboard.Press(key);

        // La operación ya terminó: se devuelve una tarea "completada" sin crear hilos ni esperas.
        return Task.CompletedTask;
    }
}
