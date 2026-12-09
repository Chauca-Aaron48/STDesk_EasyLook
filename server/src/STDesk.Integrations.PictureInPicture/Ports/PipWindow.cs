namespace STDesk.Integrations.PictureInPicture.Ports;

/// <summary>Una ventana flotante de imagen en imagen abierta en el PC.</summary>
/// <param name="Handle">Identificador de la ventana en Windows (HWND).</param>
/// <param name="SourceApp">Proceso del navegador en minúsculas ("brave", "chrome"...). Coincide
/// con el <c>source</c> de las acciones <c>media.*</c>.</param>
/// <param name="Title">Título de la ventana.</param>
/// <param name="Width">Ancho en píxeles.</param>
/// <param name="Height">Alto en píxeles.</param>
public sealed record PipWindow(nint Handle, string SourceApp, string Title, int Width, int Height);
