using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using STDesk.Integrations.Media.Ports;
using Windows.ApplicationModel;

namespace STDesk.Integrations.Media.Adapters;

internal static class WindowsAppIcon
{
    private const int IconSize = 96;
    private const ulong MaxIconBytes = 1024 * 1024;

    public static async Task<MediaArtwork?> ReadAsync(string sourceApp, CancellationToken cancellationToken)
    {
        try
        {
            if (sourceApp.Contains('!'))
            {
                using var logo = await AppInfo.GetFromAppUserModelId(sourceApp).DisplayInfo
                    .GetLogo(new Windows.Foundation.Size(IconSize, IconSize))
                    .OpenReadAsync().AsTask(cancellationToken);
                if (logo.Size is 0 or > MaxIconBytes)
                {
                    return null;
                }

                using Stream input = logo.AsStreamForRead();
                using var output = new MemoryStream((int)logo.Size);
                await input.CopyToAsync(output, cancellationToken);
                return new MediaArtwork(output.ToArray(), logo.ContentType);
            }

            string processName = sourceApp.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)
                ? Path.GetFileNameWithoutExtension(sourceApp)
                : sourceApp;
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
                        return new MediaArtwork(output.ToArray(), "image/png");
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
            // Una sesión puede desaparecer o no dar acceso a su icono.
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
