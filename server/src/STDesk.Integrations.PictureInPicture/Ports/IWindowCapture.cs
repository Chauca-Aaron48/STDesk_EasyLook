using STDesk.Core.Video;

namespace STDesk.Integrations.PictureInPicture.Ports;

/// <summary>Puerto: captura una ventana como una secuencia de fotogramas JPEG.</summary>
public interface IWindowCapture
{
    /// <summary>
    /// Fotogramas de la ventana <paramref name="window"/> hasta que se cierre o se cancele.
    /// Si el consumidor va lento, se descartan los fotogramas intermedios: siempre recibe
    /// el más reciente.
    /// </summary>
    IAsyncEnumerable<VideoFrame> CaptureAsync(nint window, CancellationToken cancellationToken);
}
