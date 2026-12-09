using STDesk.Integrations.PictureInPicture.Ports;

namespace STDesk.Integrations.PictureInPicture;

/// <summary>Datos del topic <c>pip.window</c>: si hay una ventana flotante que ver en el teléfono.</summary>
/// <param name="IsOpen">true si hay una ventana flotante abierta.</param>
/// <param name="SourceApp">Navegador que la abrió ("brave"); vacío si no hay ninguna.</param>
/// <param name="Title">Título de la ventana; vacío si no hay ninguna.</param>
/// <param name="Width">Ancho en píxeles; 0 si no hay ninguna.</param>
/// <param name="Height">Alto en píxeles; 0 si no hay ninguna.</param>
public sealed record PipWindowState(bool IsOpen, string SourceApp, string Title, int Width, int Height)
{
    public static readonly PipWindowState Closed = new(false, "", "", 0, 0);

    public static PipWindowState From(PipWindow? window) => window is null
        ? Closed
        : new PipWindowState(true, window.SourceApp, window.Title, window.Width, window.Height);
}
