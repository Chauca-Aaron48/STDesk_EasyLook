using System.Runtime.InteropServices;
using STDesk.Integrations.PictureInPicture.Ports;

namespace STDesk.Integrations.PictureInPicture.Adapters;

/// <summary>
/// Oculta la ventana flotante moviéndola fuera de todos los monitores.
/// </summary>
/// <remarks>
/// Minimizarla no sirve: Windows deja de entregar fotogramas de una ventana minimizada. Fuera
/// de la pantalla, el navegador la sigue dibujando y Windows.Graphics.Capture la sigue viendo.
/// </remarks>
internal sealed partial class Win32WindowHider : IWindowHider
{
    /// <summary>
    /// Posición fuera de todos los monitores. Comprobado con Brave: la ventana flotante sigue
    /// reproduciendo y capturándose ahí.
    /// </summary>
    private const int OffscreenPosition = -32000;

    /// <summary>Separación del borde al devolver una ventana olvidada fuera de la pantalla.</summary>
    private const int CornerMargin = 24;

    private const uint SwpNoSize = 0x0001;
    private const uint SwpNoZOrder = 0x0004;
    private const uint SwpNoActivate = 0x0010;
    private const uint MoveFlags = SwpNoSize | SwpNoZOrder | SwpNoActivate;

    private const int SmXVirtualScreen = 76;
    private const int SmYVirtualScreen = 77;
    private const int SmCxVirtualScreen = 78;
    private const int SmCyVirtualScreen = 79;
    private const uint SpiGetWorkArea = 0x0030;

    private readonly Lock _lock = new();

    /// <summary>Ventanas ocultas: cuántos teléfonos las ven y dónde estaban.</summary>
    private readonly Dictionary<nint, HiddenWindow> _hidden = [];

    public IDisposable Hide(nint window)
    {
        lock (_lock)
        {
            if (_hidden.TryGetValue(window, out HiddenWindow? hidden))
            {
                hidden.Viewers++;
            }
            else if (GetWindowRect(window, out Rect rect))
            {
                _hidden[window] = new HiddenWindow(rect.Left, rect.Top);
                _ = SetWindowPos(window, 0, OffscreenPosition, OffscreenPosition, 0, 0, MoveFlags);
            }
            else
            {
                return NoOp.Instance; // la ventana ya no existe
            }
        }

        return new Restorer(this, window);
    }

    public void BringBackIfStranded(nint window)
    {
        lock (_lock)
        {
            if (_hidden.ContainsKey(window) || !GetWindowRect(window, out Rect rect))
            {
                return;
            }

            (int left, int top, int width, int height) = VirtualScreen();
            bool isOnScreen = rect.Right > left && rect.Left < left + width && rect.Bottom > top && rect.Top < top + height;
            if (isOnScreen || !SystemParametersInfoW(SpiGetWorkArea, 0, out Rect workArea, 0))
            {
                return;
            }

            // Esquina inferior derecha del monitor principal, donde los navegadores la abren.
            _ = SetWindowPos(
                window,
                0,
                workArea.Right - (rect.Right - rect.Left) - CornerMargin,
                workArea.Bottom - (rect.Bottom - rect.Top) - CornerMargin,
                0,
                0,
                MoveFlags);
        }
    }

    private void Release(nint window)
    {
        lock (_lock)
        {
            if (!_hidden.TryGetValue(window, out HiddenWindow? hidden) || --hidden.Viewers > 0)
            {
                return;
            }

            _hidden.Remove(window);
            // Si la ventana se cerró mientras estaba oculta, la llamada simplemente falla.
            _ = SetWindowPos(window, 0, hidden.Left, hidden.Top, 0, 0, MoveFlags);
        }
    }

    /// <summary>Rectángulo que abarca todos los monitores juntos.</summary>
    private static (int Left, int Top, int Width, int Height) VirtualScreen() => (
        GetSystemMetrics(SmXVirtualScreen),
        GetSystemMetrics(SmYVirtualScreen),
        GetSystemMetrics(SmCxVirtualScreen),
        GetSystemMetrics(SmCyVirtualScreen));

    private sealed class HiddenWindow(int left, int top)
    {
        public int Left { get; } = left;

        public int Top { get; } = top;

        public int Viewers { get; set; } = 1;
    }

    /// <summary>Devuelve la ventana a su sitio al desecharse (una sola vez).</summary>
    private sealed class Restorer(Win32WindowHider owner, nint window) : IDisposable
    {
        private int _disposed;

        public void Dispose()
        {
            if (Interlocked.Exchange(ref _disposed, 1) == 0)
            {
                owner.Release(window);
            }
        }
    }

    private sealed class NoOp : IDisposable
    {
        public static readonly NoOp Instance = new();

        public void Dispose()
        {
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Rect
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetWindowRect(nint window, out Rect rect);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetWindowPos(nint window, nint insertAfter, int x, int y, int width, int height, uint flags);

    [LibraryImport("user32.dll")]
    private static partial int GetSystemMetrics(int index);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SystemParametersInfoW(uint action, uint parameter, out Rect value, uint winIni);
}
