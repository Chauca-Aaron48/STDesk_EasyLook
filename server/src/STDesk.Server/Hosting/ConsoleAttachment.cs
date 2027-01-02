using System.Runtime.InteropServices;
using System.Text;

namespace STDesk.Server.Hosting;

/// <summary>
/// La consola del programa. En Debug STDesk es una aplicación de consola (se ven los logs al
/// depurar); en Release es una aplicación de Windows sin ventana, para que al arrancar con Windows
/// no aparezca una consola negra.
/// </summary>
/// <remarks>
/// Sin ventana propia, lo que escriben los comandos (<c>--dispositivos</c>...) se perdería. Por eso,
/// antes de escribir, se engancha a la consola de la terminal desde la que se lanzó, si la hay.
/// </remarks>
internal static class ConsoleAttachment
{
    private const int AttachParentProcess = -1;

    /// <summary>true si el proceso tiene consola (propia o la de la terminal que lo lanzó).</summary>
    public static bool HasConsole => GetConsoleWindow() != IntPtr.Zero;

    /// <summary>
    /// Se asegura de que <see cref="Console"/> escribe en una consola: la propia o la de la
    /// terminal que lanzó el programa. Devuelve false si no hay ninguna (p. ej. doble clic en el
    /// <c>.exe</c> de Release); entonces lo escrito se pierde, sin error.
    /// </summary>
    public static bool EnsureConsole()
    {
        if (!HasConsole)
        {
            if (!AttachConsole(AttachParentProcess))
            {
                return false;
            }

            // Console guardó unas salidas vacías al no haber consola: se abren de nuevo.
            Console.SetOut(new StreamWriter(Console.OpenStandardOutput()) { AutoFlush = true });
            Console.SetError(new StreamWriter(Console.OpenStandardError()) { AutoFlush = true });
        }

        UseUtf8();
        return true;
    }

    /// <summary>
    /// Títulos con tildes, emojis o japonés: la consola de Windows usa por defecto una codificación
    /// antigua que los mostraría como "?". Sin consola no hace nada.
    /// </summary>
    public static void UseUtf8()
    {
        if (!HasConsole)
        {
            return;
        }

        try
        {
            Console.OutputEncoding = Encoding.UTF8;
        }
        catch (IOException)
        {
            // La salida va a un archivo o tubería: no hay página de códigos que cambiar.
        }
    }

    [DllImport("kernel32.dll")]
    private static extern IntPtr GetConsoleWindow();

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool AttachConsole(int processId);
}
