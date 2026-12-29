using STDesk.Integrations.Discord.Ports;
using STDesk.Platform.Windows.Icons;

namespace STDesk.Integrations.Discord.Adapters;

/// <summary>Lee el icono con el lector compartido de STDesk.Platform.Windows.</summary>
internal sealed class WindowsAppIconReader : IAppIconReader
{
    public async Task<IconImage?> ReadAsync(string app, CancellationToken cancellationToken)
    {
        AppIcon? icon = await Task.Run(() => WindowsAppIcon.ReadAsync(app, cancellationToken), cancellationToken);
        return icon is null ? null : new IconImage(icon.Content, icon.ContentType);
    }
}
