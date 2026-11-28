namespace STDesk.Platform.Windows.Input;

/// <summary>
/// Códigos de tecla virtual de Windows que usa STDesk.
/// </summary>
/// <remarks>
/// Un <c>enum</c> en lugar de constantes sueltas: el compilador impide pasar un número cualquiera
/// donde se espera una tecla (en C++ sería un <c>enum class VirtualKey : uint16_t</c>).
/// Lista completa: https://learn.microsoft.com/windows/win32/inputdev/virtual-key-codes
/// </remarks>
public enum VirtualKey : ushort
{
    VolumeMute = 0xAD,
    VolumeDown = 0xAE,
    VolumeUp = 0xAF,
    MediaNextTrack = 0xB0,
    MediaPreviousTrack = 0xB1,
    MediaPlayPause = 0xB3,
}
