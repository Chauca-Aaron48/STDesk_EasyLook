using System.ComponentModel;
using System.Runtime.InteropServices;

namespace STDesk.Platform.Windows.Input;

/// <summary>
/// Implementación de <see cref="IKeyboardSimulator"/> con la API Win32 <c>SendInput</c>.
/// </summary>
/// <remarks>
/// Sustituye a <c>keybd_event</c>, que Microsoft marca como obsoleta. Ventaja clave:
/// <c>SendInput</c> inserta "tecla abajo" y "tecla arriba" de forma atómica, sin que otra
/// entrada (del teclado real, por ejemplo) se intercale entre ambas.
///
/// <c>partial</c> permite que el generador de código de <c>[LibraryImport]</c> escriba la otra
/// "mitad" de la clase (el código de llamada a la DLL) durante la compilación.
/// </remarks>
internal sealed partial class SendInputKeyboardSimulator : IKeyboardSimulator
{
    private const uint InputKeyboard = 1;
    private const uint KeyEventExtendedKey = 0x0001;
    private const uint KeyEventKeyUp = 0x0002;

    public void Press(VirtualKey key)
    {
        Input[] inputs =
        [
            CreateKeyboardInput(key, KeyEventExtendedKey),
            CreateKeyboardInput(key, KeyEventExtendedKey | KeyEventKeyUp),
        ];

        uint insertedCount = SendInput((uint)inputs.Length, inputs, Marshal.SizeOf<Input>());

        // SendInput devuelve cuántos eventos insertó; si no son todos, algo lo bloqueó
        // (p. ej. UIPI: un programa con permisos de administrador tiene el foco).
        if (insertedCount != inputs.Length)
        {
            throw new Win32Exception(Marshal.GetLastPInvokeError());
        }
    }

    private static Input CreateKeyboardInput(VirtualKey key, uint flags) => new()
    {
        Type = InputKeyboard,
        Data = new InputUnion
        {
            Keyboard = new KeyboardInput { VirtualKeyCode = (ushort)key, Flags = flags },
        },
    };

    // ── Interop con user32.dll ──────────────────────────────────────────────
    // Las estructuras replican EXACTAMENTE la memoria de las de C en <winuser.h>,
    // porque se pasan tal cual a la DLL nativa.

    [LibraryImport("user32.dll", SetLastError = true)]
    private static partial uint SendInput(uint inputCount, Input[] inputs, int inputSize);

    /// <summary>Equivale a <c>INPUT</c> de Win32.</summary>
    [StructLayout(LayoutKind.Sequential)]
    private struct Input
    {
        public uint Type;
        public InputUnion Data;
    }

    /// <summary>
    /// Equivale al <c>union</c> de C dentro de <c>INPUT</c>. C# no tiene <c>union</c>: se emula
    /// colocando todos los campos en el offset 0. Incluimos <see cref="MouseInput"/> (el miembro
    /// más grande) aunque no lo usemos, para que el tamaño total coincida con el de Windows.
    /// </summary>
    [StructLayout(LayoutKind.Explicit)]
    private struct InputUnion
    {
        [FieldOffset(0)]
        public MouseInput Mouse;

        [FieldOffset(0)]
        public KeyboardInput Keyboard;
    }

    /// <summary>Equivale a <c>MOUSEINPUT</c> de Win32.</summary>
    [StructLayout(LayoutKind.Sequential)]
    private struct MouseInput
    {
        public int DeltaX;
        public int DeltaY;
        public uint MouseData;
        public uint Flags;
        public uint Time;
        public nint ExtraInfo;
    }

    /// <summary>Equivale a <c>KEYBDINPUT</c> de Win32.</summary>
    [StructLayout(LayoutKind.Sequential)]
    private struct KeyboardInput
    {
        public ushort VirtualKeyCode;
        public ushort ScanCode;
        public uint Flags;
        public uint Time;
        public nint ExtraInfo;
    }
}
