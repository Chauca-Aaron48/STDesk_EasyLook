using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using Windows.ApplicationModel;

namespace STDesk.Platform.Windows.Icons;

/// <summary>Icono de una aplicación instalada.</summary>
/// <param name="Content">Bytes de la imagen.</param>
/// <param name="ContentType">Tipo MIME, p. ej. "image/png".</param>
public sealed record AppIcon(byte[] Content, string ContentType);

/// <summary>
/// Lee el icono de una aplicación de Windows: el logo de una app de la Microsoft Store o el
/// icono del ejecutable de un proceso. Lo comparten las integraciones que muestran apps
/// (media, discord...).
/// </summary>
public static class WindowsAppIcon
{
    private const int IconSize = 96;
    private const ulong MaxIconBytes = 1024 * 1024;

    /// <summary>Por debajo, el logo sin placa se vería borroso en el móvil.</summary>
    private const int MinUnplatedSize = IconSize / 2;

    /// <summary>Por encima, se envía una imagen mucho mayor de lo que se muestra.</summary>
    private const int MaxUnplatedSize = 256;

    /// <summary>
    /// Icono de <paramref name="app"/>, o null si no se encuentra.
    /// </summary>
    /// <param name="app">Id de una app de la Store ("SpotifyAB.SpotifyMusic_...!Spotify"), nombre
    /// de un proceso ("Discord", "brave") o de su ejecutable ("brave.exe").</param>
    /// <param name="cancellationToken">Cancela la lectura.</param>
    public static async Task<AppIcon?> ReadAsync(string app, CancellationToken cancellationToken)
    {
        try
        {
            if (app.Contains('!'))
            {
                AppInfo info = AppInfo.GetFromAppUserModelId(app);
                string? unplated = UnplatedLogoPath(info.Package.InstalledLocation.Path);
                if (unplated is not null)
                {
                    return new AppIcon(await File.ReadAllBytesAsync(unplated, cancellationToken), "image/png");
                }

                using var logo = await info.DisplayInfo
                    .GetLogo(new global::Windows.Foundation.Size(IconSize, IconSize))
                    .OpenReadAsync().AsTask(cancellationToken);
                if (logo.Size is 0 or > MaxIconBytes)
                {
                    return null;
                }

                using Stream input = logo.AsStreamForRead();
                using var output = new MemoryStream((int)logo.Size);
                await input.CopyToAsync(output, cancellationToken);
                return new AppIcon(output.ToArray(), logo.ContentType);
            }

            string processName = app.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)
                ? Path.GetFileNameWithoutExtension(app)
                : app;
            Process[] processes = Process.GetProcessesByName(processName);
            try
            {
                foreach (Process process in processes)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    string? executablePath = ExecutablePath(process);
                    if (executablePath is null)
                    {
                        continue;
                    }

                    using Icon? icon = Icon.ExtractIcon(executablePath, 0, IconSize);
                    if (icon is not null)
                    {
                        using Bitmap bitmap = icon.ToBitmap();
                        using var output = new MemoryStream();
                        bitmap.Save(output, ImageFormat.Png);
                        return new AppIcon(output.ToArray(), "image/png");
                    }
                }
            }
            finally
            {
                foreach (Process process in processes)
                {
                    process.Dispose();
                }
            }
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            // Una app puede cerrarse o no dar acceso a su icono.
        }

        return null;
    }

    /// <summary>
    /// Ruta del logo "sin placa" más grande de un paquete de la Store, o null si no tiene.
    /// </summary>
    /// <remarks>
    /// El logo que da <c>GetLogo</c> es el "con placa": un dibujo blanco pensado para ir sobre
    /// un fondo de color. El paquete trae además versiones sin placa
    /// (<c>*.targetsize-256_altform-unplated.png</c>): el icono completo, con sus colores y sin
    /// fondo, el que Windows usa en la barra de tareas. Se descartan las de tema claro
    /// (<c>lightunplated</c>) y las de alto contraste (<c>_contrast-*</c>). Si hay varios
    /// logos, se prefiere el de la lista de apps (<c>Square44x44Logo</c>).
    /// </remarks>
    internal static string? UnplatedLogoPath(string packageFolder)
    {
        var options = new EnumerationOptions
        {
            RecurseSubdirectories = true,
            MaxRecursionDepth = 3,
            IgnoreInaccessible = true,
        };
        return Directory.EnumerateFiles(packageFolder, "*_altform-unplated.png", options)
            .Select(path => (Path: path, Name: Path.GetFileName(path)))
            .Select(file => (file.Path, file.Name, Size: TargetSize(file.Name)))
            .Where(file => file.Size is >= MinUnplatedSize and <= MaxUnplatedSize)
            .OrderByDescending(file => file.Name.StartsWith("Square44x44Logo.", StringComparison.OrdinalIgnoreCase))
            .ThenByDescending(file => file.Size)
            .Select(file => file.Path)
            .FirstOrDefault();
    }

    /// <summary>Lado en píxeles de "Logo.targetsize-256_altform-unplated.png" (256), o 0.</summary>
    private static int TargetSize(string fileName)
    {
        const string Marker = ".targetsize-";
        int start = fileName.IndexOf(Marker, StringComparison.OrdinalIgnoreCase);
        if (start < 0)
        {
            return 0;
        }

        start += Marker.Length;
        int end = fileName.IndexOf('_', start);
        return end > start && int.TryParse(fileName.AsSpan(start, end - start), out int size) ? size : 0;
    }

    private static string? ExecutablePath(Process process)
    {
        try
        {
            return process.MainModule?.FileName;
        }
        catch (Exception exception) when (exception is Win32Exception or InvalidOperationException)
        {
            return null;
        }
    }
}
