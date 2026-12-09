namespace STDesk.Core.Video;

/// <summary>
/// Fuente de vídeo en directo que una integración ofrece al teléfono (p. ej. la ventana
/// flotante de un navegador). El servidor la expone en <c>/video/{Id}</c>.
/// </summary>
/// <remarks>
/// Igual que con <see cref="Integrations.IIntegration"/>, el núcleo solo conoce esta interfaz:
/// no sabe cómo se captura la imagen ni de dónde sale.
/// </remarks>
public interface IVideoSource
{
    /// <summary>Identificador estable de la fuente, usado en la URL (p. ej. "pip").</summary>
    string Id { get; }

    /// <summary>
    /// Fotogramas mientras haya algo que emitir. La secuencia termina sola cuando la fuente
    /// desaparece (p. ej. se cierra la ventana), o enseguida si no hay nada que emitir.
    /// Cada llamada es una emisión independiente: se detiene al cancelar el token.
    /// </summary>
    IAsyncEnumerable<VideoFrame> ReadFramesAsync(CancellationToken cancellationToken);
}

/// <summary>Un fotograma comprimido en JPEG.</summary>
/// <param name="Jpeg">La imagen JPEG completa.</param>
/// <param name="Width">Ancho en píxeles.</param>
/// <param name="Height">Alto en píxeles.</param>
public sealed record VideoFrame(ReadOnlyMemory<byte> Jpeg, int Width, int Height);
