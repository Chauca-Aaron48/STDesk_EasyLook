namespace STDesk.Core.Assets;

/// <summary>
/// Almacén de archivos binarios (imágenes) que el teléfono descarga por HTTP.
/// </summary>
/// <remarks>
/// Una imagen no viaja bien dentro de los mensajes de estado: se reenviaría entera con cada
/// cambio (p. ej. al pausar). En su lugar, la integración la guarda aquí, publica solo su id en
/// el estado y el teléfono la descarga una vez desde <c>GET /assets/{id}</c>.
///
/// El id se calcula a partir del contenido: la misma imagen siempre tiene el mismo id, así que
/// guardar otra vez una imagen que ya está no cambia el estado publicado.
/// </remarks>
public interface IAssetStore
{
    /// <summary>Guarda un archivo y devuelve su id.</summary>
    /// <param name="content">Contenido del archivo.</param>
    /// <param name="contentType">Tipo MIME, p. ej. "image/png".</param>
    string Add(byte[] content, string contentType);
}
