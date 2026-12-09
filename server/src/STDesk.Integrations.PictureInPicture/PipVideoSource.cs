using System.Runtime.CompilerServices;
using Microsoft.Extensions.Logging;
using STDesk.Core.Video;
using STDesk.Integrations.PictureInPicture.Ports;

namespace STDesk.Integrations.PictureInPicture;

/// <summary>
/// Vídeo de la ventana flotante, en <c>/video/pip</c>. Cada teléfono que lo abre recibe su
/// propia captura, que empieza al conectarse y termina al salir o al cerrarse la ventana.
/// </summary>
/// <remarks>
/// Mientras se emite, la ventana sale de la pantalla del PC: el vídeo "se mueve" al teléfono.
/// Vuelve a su sitio cuando el último teléfono deja de verlo.
/// </remarks>
public sealed class PipVideoSource : IVideoSource
{
    private readonly IPipWindowFinder _windowFinder;
    private readonly IWindowCapture _windowCapture;
    private readonly IWindowHider _windowHider;
    private readonly ILogger<PipVideoSource> _logger;

    public PipVideoSource(
        IPipWindowFinder windowFinder,
        IWindowCapture windowCapture,
        IWindowHider windowHider,
        ILogger<PipVideoSource> logger)
    {
        _windowFinder = windowFinder;
        _windowCapture = windowCapture;
        _windowHider = windowHider;
        _logger = logger;
    }

    public string Id => PictureInPictureIntegration.IntegrationId;

    public async IAsyncEnumerable<VideoFrame> ReadFramesAsync(
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        PipWindow? window = _windowFinder.Find();
        if (window is null)
        {
            _logger.NoWindowToCapture();
            yield break;
        }

        _logger.CaptureStarted(window.SourceApp);

        // "using" en un iterador: la ventana vuelve a su sitio cuando termina la emisión, tanto
        // si se cierra la ventana como si el teléfono se va (el servidor deja de recorrer la secuencia).
        using (_windowHider.Hide(window.Handle))
        {
            await foreach (VideoFrame frame in _windowCapture.CaptureAsync(window.Handle, cancellationToken))
            {
                yield return frame;
            }
        }

        _logger.CaptureEnded(window.SourceApp);
    }
}
