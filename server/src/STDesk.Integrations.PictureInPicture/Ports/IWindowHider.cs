namespace STDesk.Integrations.PictureInPicture.Ports;

/// <summary>
/// Puerto: quita la ventana flotante de la pantalla del PC mientras su vídeo se ve en el
/// teléfono, sin que el navegador deje de dibujarla (así la captura sigue funcionando).
/// </summary>
public interface IWindowHider
{
    /// <summary>
    /// Saca la ventana de la pantalla. Al desechar el resultado vuelve a su sitio. Si varios
    /// teléfonos la están viendo, solo vuelve cuando se desecha el último.
    /// </summary>
    IDisposable Hide(nint window);

    /// <summary>
    /// Si la ventana quedó fuera de la pantalla sin que nadie la esté viendo (p. ej. el servidor
    /// se cerró de golpe), la devuelve a una esquina visible.
    /// </summary>
    void BringBackIfStranded(nint window);
}
