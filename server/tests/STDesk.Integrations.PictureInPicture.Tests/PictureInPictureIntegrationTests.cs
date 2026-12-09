using Microsoft.Extensions.Logging.Abstractions;
using STDesk.Core.Video;
using STDesk.Integrations.PictureInPicture.Ports;

namespace STDesk.Integrations.PictureInPicture.Tests;

public class PictureInPictureIntegrationTests
{
    private static readonly PipWindow BraveWindow = new(42, "brave", "Imagen en imagen", 480, 270);

    [Fact]
    public async Task RunAsync_PublishesOnlyWhenTheWindowChanges()
    {
        var finder = new FakeWindowFinder();
        var publisher = new RecordingStatePublisher();
        using var stop = new CancellationTokenSource();

        // Búsquedas 1-2: sin ventana. 3-4: abierta. 5: cerrada y se para el bucle.
        finder.OnFind = call =>
        {
            finder.Window = call is 3 or 4 ? BraveWindow : null;
            if (call == 5)
            {
                stop.Cancel();
            }
        };

        var hider = new FakeWindowHider();
        var integration = new PictureInPictureIntegration(
            finder, hider, publisher, NullLogger<PictureInPictureIntegration>.Instance, new InstantTimeProvider());

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => integration.RunAsync(stop.Token));

        Assert.Equal(
            [
                PipWindowState.Closed,
                new PipWindowState(true, "brave", "Imagen en imagen", 480, 270),
                PipWindowState.Closed,
            ],
            publisher.Published.Select(published => (PipWindowState)published.Data));
        Assert.All(publisher.Published, published => Assert.Equal("pip.window", published.Topic));

        // Cada vez que se encuentra la ventana se comprueba si quedó fuera de la pantalla.
        Assert.Equal([BraveWindow.Handle, BraveWindow.Handle], hider.Rescued);
    }

    [Fact]
    public async Task ReadFramesAsync_NoWindow_EndsWithoutCapturing()
    {
        var capture = new FakeWindowCapture();
        var hider = new FakeWindowHider();
        var source = new PipVideoSource(new FakeWindowFinder(), capture, hider, NullLogger<PipVideoSource>.Instance);

        List<VideoFrame> frames = await ReadAllAsync(source);

        Assert.Empty(frames);
        Assert.Empty(capture.CapturedWindows);
        Assert.Empty(hider.Hidden);
    }

    [Fact]
    public async Task ReadFramesAsync_WithWindow_StreamsItsFramesWhileHidden()
    {
        var capture = new FakeWindowCapture();
        capture.Frames.Add(new VideoFrame(new byte[] { 1 }, 480, 270));
        capture.Frames.Add(new VideoFrame(new byte[] { 2 }, 480, 270));
        var hider = new FakeWindowHider();
        var source = new PipVideoSource(
            new FakeWindowFinder { Window = BraveWindow }, capture, hider, NullLogger<PipVideoSource>.Instance);

        List<VideoFrame> frames = await ReadAllAsync(source);

        Assert.Equal(capture.Frames, frames);
        Assert.Equal([BraveWindow.Handle], capture.CapturedWindows);
        Assert.Equal([BraveWindow.Handle], hider.Hidden);
        Assert.Equal([BraveWindow.Handle], hider.Restored);
        Assert.Equal("pip", source.Id);
    }

    [Fact]
    public async Task ReadFramesAsync_PhoneLeavesEarly_PutsTheWindowBack()
    {
        var capture = new FakeWindowCapture();
        capture.Frames.Add(new VideoFrame(new byte[] { 1 }, 480, 270));
        capture.Frames.Add(new VideoFrame(new byte[] { 2 }, 480, 270));
        var hider = new FakeWindowHider();
        var source = new PipVideoSource(
            new FakeWindowFinder { Window = BraveWindow }, capture, hider, NullLogger<PipVideoSource>.Instance);

        // El teléfono cierra el vídeo tras el primer fotograma: el servidor deja de recorrer la secuencia.
        await foreach (VideoFrame _ in source.ReadFramesAsync(CancellationToken.None))
        {
            Assert.Empty(hider.Restored); // mientras se emite, sigue oculta
            break;
        }

        Assert.Equal([BraveWindow.Handle], hider.Restored);
    }

    private static async Task<List<VideoFrame>> ReadAllAsync(PipVideoSource source)
    {
        var frames = new List<VideoFrame>();
        await foreach (VideoFrame frame in source.ReadFramesAsync(CancellationToken.None))
        {
            frames.Add(frame);
        }

        return frames;
    }

    /// <summary>Reloj cuyas esperas terminan al instante: el bucle de sondeo no espera 1 s.</summary>
    private sealed class InstantTimeProvider : TimeProvider
    {
        public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period) =>
            base.CreateTimer(callback, state, TimeSpan.Zero, period);
    }
}
