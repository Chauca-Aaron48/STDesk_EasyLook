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
                using var logo = await AppInfo.GetFromAppUserModelId(app).DisplayInfo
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
