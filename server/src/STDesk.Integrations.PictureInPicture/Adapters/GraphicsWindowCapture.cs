using System.Runtime.CompilerServices;
using System.Threading.Channels;
using Microsoft.Extensions.Logging;
using STDesk.Core.Video;
using STDesk.Integrations.PictureInPicture.Ports;
using Windows.Foundation;
using Windows.Graphics;
using Windows.Graphics.Capture;
using Windows.Graphics.DirectX;
using Windows.Graphics.DirectX.Direct3D11;
using Windows.Graphics.Imaging;
using Windows.Storage.Streams;

namespace STDesk.Integrations.PictureInPicture.Adapters;

/// <summary>
/// Captura una ventana con Windows.Graphics.Capture (la API de la Xbox Game Bar y de la
/// grabación de pantalla de Windows) y comprime cada fotograma en JPEG.
/// </summary>
/// <remarks>
/// Funciona aunque la ventana esté tapada por otras. El contenido protegido (Netflix, Disney+...)
/// sale en negro: Windows lo bloquea a propósito.
/// </remarks>
internal sealed class GraphicsWindowCapture : IWindowCapture
{
    private readonly ILogger<GraphicsWindowCapture> _logger;

    public GraphicsWindowCapture(ILogger<GraphicsWindowCapture> logger) => _logger = logger;

    public async IAsyncEnumerable<VideoFrame> CaptureAsync(
        nint window,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        if (!GraphicsCaptureSession.IsSupported())
        {
            yield break;
        }

        using var capture = new WindowCaptureSession(window, _logger);
        await foreach (VideoFrame frame in capture.Frames.ReadAllAsync(cancellationToken))
        {
            yield return frame;
        }
    }

    /// <summary>Una captura en marcha. Al desecharla se detiene y libera la GPU.</summary>
    private sealed class WindowCaptureSession : IDisposable
    {
        private const DirectXPixelFormat PixelFormat = DirectXPixelFormat.B8G8R8A8UIntNormalized;

        /// <summary>
        /// Fotogramas que se comprimen a la vez. Cada uno tarda unos 55 ms (copia desde la GPU y
        /// llamadas asíncronas de Windows), casi sin importar su tamaño: de uno en uno no se pasaba
        /// de unos 18 por segundo. Solapándolos se llega a <see cref="MaxFramesPerSecond"/>.
        /// </summary>
        private const int MaxConcurrentEncodes = 3;

        /// <summary>Un búfer por cada fotograma que se está copiando, más uno libre para el siguiente.</summary>
        private const int BufferCount = MaxConcurrentEncodes + 1;

        /// <summary>Más fotogramas por segundo no se notan en el teléfono y gastan red y CPU.</summary>
        private const int MaxFramesPerSecond = 30;

        /// <summary>Lado mayor máximo: una ventana más grande se reduce antes de enviarla.</summary>
        private const int MaxLongEdge = 1280;

        private const float JpegQuality = 0.75f;

        /// <summary>Medio fotograma de una pantalla de 60 Hz.</summary>
        private static readonly TimeSpan PacingTolerance = TimeSpan.FromMilliseconds(8);

        private readonly ILogger _logger;
        private readonly IDirect3DDevice _device;
        private readonly GraphicsCaptureItem _item;
        private readonly Direct3D11CaptureFramePool _framePool;
        private readonly GraphicsCaptureSession _session;

        // Capacidad 1 y DropOldest: si el teléfono va lento, se queda solo el fotograma más nuevo.
        private readonly Channel<VideoFrame> _frames = Channel.CreateBounded<VideoFrame>(
            new BoundedChannelOptions(1) { FullMode = BoundedChannelFullMode.DropOldest });

        private readonly Lock _sendLock = new();

        private SizeInt32 _poolSize;
        private readonly FramePacer _pacer = new(MaxFramesPerSecond, PacingTolerance);
        private readonly long _startTimestamp = TimeProvider.System.GetTimestamp();
        private int _encodesInFlight;

        /// <summary>Número de orden de cada fotograma capturado, para no enviar uno más viejo que otro ya enviado.</summary>
        private long _nextSequence;
        private long _lastSentSequence;
        private bool _encodeFailed;

        public WindowCaptureSession(nint window, ILogger logger)
        {
            _logger = logger;
            _device = CaptureInterop.CreateDevice();
            _item = CaptureInterop.CreateItemForWindow(window);
            _poolSize = _item.Size;

            // "FreeThreaded": los fotogramas llegan en hilos del sistema, sin bucle de mensajes.
            _framePool = Direct3D11CaptureFramePool.CreateFreeThreaded(_device, PixelFormat, BufferCount, _poolSize);
            _framePool.FrameArrived += OnFrameArrived;
            _item.Closed += OnItemClosed;

            _session = _framePool.CreateCaptureSession(_item);
            _session.IsCursorCaptureEnabled = false;
            _session.StartCapture();
        }

        public ChannelReader<VideoFrame> Frames => _frames.Reader;

        public void Dispose()
        {
            _framePool.FrameArrived -= OnFrameArrived;
            _item.Closed -= OnItemClosed;
            _session.Dispose();
            _framePool.Dispose();
            _device.Dispose();
            _frames.Writer.TryComplete();
        }

        private void OnItemClosed(GraphicsCaptureItem sender, object args) => _frames.Writer.TryComplete();

        private void OnFrameArrived(Direct3D11CaptureFramePool sender, object args)
        {
            Direct3D11CaptureFrame? frame = sender.TryGetNextFrame();
            if (frame is null)
            {
                return;
            }

            // La ventana cambió de tamaño: el búfer se rehace con el tamaño nuevo.
            SizeInt32 contentSize = frame.ContentSize;
            if (contentSize.Width != _poolSize.Width || contentSize.Height != _poolSize.Height)
            {
                _poolSize = contentSize;
                sender.Recreate(_device, PixelFormat, BufferCount, contentSize);
            }

            // Se descarta el fotograma si llega demasiado pronto o si ya se comprimen demasiados.
            if (!_pacer.TryAccept(TimeProvider.System.GetElapsedTime(_startTimestamp)))
            {
                frame.Dispose();
                return;
            }

            if (Interlocked.Increment(ref _encodesInFlight) > MaxConcurrentEncodes)
            {
                Interlocked.Decrement(ref _encodesInFlight);
                frame.Dispose();
                return;
            }

            _ = EncodeAsync(frame, contentSize, Interlocked.Increment(ref _nextSequence));
        }

        private async Task EncodeAsync(Direct3D11CaptureFrame frame, SizeInt32 contentSize, long sequence)
        {
            try
            {
                SoftwareBitmap bitmap;
                using (frame)
                {
                    // Copia de la GPU a memoria normal; el fotograma se devuelve al pool enseguida.
                    bitmap = await SoftwareBitmap.CreateCopyFromSurfaceAsync(frame.Surface, BitmapAlphaMode.Ignore);
                }

                using (bitmap)
                {
                    VideoFrame? encoded = await EncodeJpegAsync(bitmap, contentSize);
                    if (encoded is not null)
                    {
                        // Al comprimir varios a la vez, uno más viejo puede terminar después que uno
                        // más nuevo: entonces se descarta, para que el vídeo nunca vaya hacia atrás.
                        lock (_sendLock)
                        {
                            if (sequence > _lastSentSequence)
                            {
                                _lastSentSequence = sequence;
                                _frames.Writer.TryWrite(encoded);
                            }
                        }
                    }
                }

                _encodeFailed = false;
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                // La captura puede cerrarse a mitad de un fotograma. Solo se avisa del primer fallo seguido.
                if (!_encodeFailed)
                {
                    _logger.FrameEncodeFailed(exception);
                    _encodeFailed = true;
                }
            }
            finally
            {
                Interlocked.Decrement(ref _encodesInFlight);
            }
        }

        private static async Task<VideoFrame?> EncodeJpegAsync(SoftwareBitmap bitmap, SizeInt32 contentSize)
        {
            // Justo después de un cambio de tamaño, el búfer puede ser mayor que la ventana: se
            // recorta a lo que de verdad ocupa.
            int width = Math.Min(contentSize.Width, bitmap.PixelWidth);
            int height = Math.Min(contentSize.Height, bitmap.PixelHeight);
            if (width <= 0 || height <= 0)
            {
                return null;
            }

            double scale = Math.Min(1.0, (double)MaxLongEdge / Math.Max(width, height));
            uint outputWidth = (uint)Math.Max(1, (int)(width * scale));
            uint outputHeight = (uint)Math.Max(1, (int)(height * scale));

            using var stream = new InMemoryRandomAccessStream();
            var options = new BitmapPropertySet
            {
                ["ImageQuality"] = new BitmapTypedValue(JpegQuality, PropertyType.Single),
            };
            BitmapEncoder encoder = await BitmapEncoder.CreateAsync(BitmapEncoder.JpegEncoderId, stream, options);
            encoder.SetSoftwareBitmap(bitmap);

            // Primero se escala la imagen entera y luego se recorta: el recorte va en píxeles ya escalados.
            encoder.BitmapTransform.ScaledWidth = (uint)Math.Max(1, (int)(bitmap.PixelWidth * scale));
            encoder.BitmapTransform.ScaledHeight = (uint)Math.Max(1, (int)(bitmap.PixelHeight * scale));
            encoder.BitmapTransform.Bounds = new BitmapBounds { X = 0, Y = 0, Width = outputWidth, Height = outputHeight };
            encoder.BitmapTransform.InterpolationMode = BitmapInterpolationMode.Linear;
            await encoder.FlushAsync();

            byte[] jpeg = new byte[stream.Size];
            using (var reader = new DataReader(stream.GetInputStreamAt(0)))
            {
                await reader.LoadAsync((uint)stream.Size);
                reader.ReadBytes(jpeg);
            }

            return new VideoFrame(jpeg, (int)outputWidth, (int)outputHeight);
        }
    }
}
