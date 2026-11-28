namespace STDesk.Platform.Windows.Input;

/// <summary>Simula pulsaciones de teclado a nivel de sistema operativo.</summary>
public interface IKeyboardSimulator
{
    /// <summary>Pulsa y suelta una tecla.</summary>
    void Press(VirtualKey key);
}
