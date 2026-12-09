using System.Diagnostics;
using System.Runtime.InteropServices;
using STDesk.Integrations.PictureInPicture.Ports;

namespace STDesk.Integrations.PictureInPicture.Adapters;

/// <summary>
/// Recorre las ventanas de nivel superior de Windows y devuelve la flotante de un navegador,
/// según <see cref="PipWindowRules"/>.
/// </summary>
internal sealed partial class Win32PipWindowFinder : IPipWindowFinder
{
    private const int GwlExStyle = -20;
    private const long WsExTopmost = 0x00000008;
    private const int DwmwaCloaked = 14;
    private const int MaxTitleLength = 512;

    public PipWindow? Find()
    {
        PipWindow? best = null;
        var processNames = new Dictionary<uint, string>();

        // FindWindowEx con padre 0 recorre las ventanas de nivel superior una a una, sin
        // necesidad de un callback como EnumWindows.
        nint window = 0;
        while ((window = FindWindowExW(0, window, null, null)) != 0)
        {
            // Primero lo barato: casi todas las ventanas se descartan aquí.
            if (!IsWindowVisible(window) || (GetWindowLongPtrW(window, GwlExStyle) & WsExTopmost) == 0)
            {
                continue;
            }

            if (!GetWindowRect(window, out Rect rect))
            {
                continue;
            }

            _ = GetWindowThreadProcessId(window, out uint processId);
            var candidate = new WindowCandidate(
                ProcessName: ProcessName(processId, processNames),
                Title: Title(window),
                IsVisible: true,
                IsMinimized: IsIconic(window),
                IsCloaked: IsCloaked(window),
                IsTopmost: true,
                Width: rect.Right - rect.Left,
                Height: rect.Bottom - rect.Top);

            if (!PipWindowRules.IsPictureInPicture(candidate))
            {
                continue;
            }

            // Si hay varias (raro), la más grande: la burbuja de controles del navegador también
            // puede estar encima un momento, pero es más pequeña que el vídeo.
            if (best is null || candidate.Width * candidate.Height > best.Width * best.Height)
            {
                best = new PipWindow(window, candidate.ProcessName.ToLowerInvariant(), candidate.Title,
                    candidate.Width, candidate.Height);
            }
        }

        return best;
    }

    private static string ProcessName(uint processId, Dictionary<uint, string> cache)
    {
        if (cache.TryGetValue(processId, out string? name))
        {
            return name;
        }

        try
        {
            using Process process = Process.GetProcessById((int)processId);
            name = process.ProcessName;
        }
        catch (Exception exception) when (exception is ArgumentException or InvalidOperationException)
        {
            name = ""; // el proceso acaba de terminar
        }

        cache[processId] = name;
        return name;
    }

    private static unsafe string Title(nint window)
    {
        char* buffer = stackalloc char[MaxTitleLength];
        int length = GetWindowTextW(window, buffer, MaxTitleLength);
        return length <= 0 ? "" : new string(buffer, 0, length);
    }

    /// <summary>Ventanas "ocultas" por el sistema (p. ej. de otro escritorio virtual).</summary>
    private static bool IsCloaked(nint window) =>
        DwmGetWindowAttribute(window, DwmwaCloaked, out int cloaked, sizeof(int)) == 0 && cloaked != 0;

    [StructLayout(LayoutKind.Sequential)]
    private struct Rect
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [LibraryImport("user32.dll", StringMarshalling = StringMarshalling.Utf16)]
    private static partial nint FindWindowExW(nint parent, nint childAfter, string? className, string? windowName);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool IsWindowVisible(nint window);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool IsIconic(nint window);

    [LibraryImport("user32.dll")]
    private static partial nint GetWindowLongPtrW(nint window, int index);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetWindowRect(nint window, out Rect rect);

    [LibraryImport("user32.dll")]
    private static partial uint GetWindowThreadProcessId(nint window, out uint processId);

    [LibraryImport("user32.dll")]
    private static unsafe partial int GetWindowTextW(nint window, char* text, int maxCount);

    [LibraryImport("dwmapi.dll")]
    private static partial int DwmGetWindowAttribute(nint window, int attribute, out int value, int size);
}
