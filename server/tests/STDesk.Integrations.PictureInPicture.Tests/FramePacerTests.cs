namespace STDesk.Integrations.PictureInPicture.Tests;

public class FramePacerTests
{
    private static readonly TimeSpan Tolerance = TimeSpan.FromMilliseconds(8);

    [Theory]
    [InlineData(60)]
    [InlineData(144)]
    public void TryAccept_FasterScreen_SendsThirtyPerSecond(int screenHz)
    {
        var pacer = new FramePacer(30, Tolerance);
        var random = new Random(1);

        // Un segundo de fotogramas de una pantalla, cada uno con hasta ±1 ms de variación.
        int accepted = Enumerable.Range(0, screenHz)
            .Select(index => TimeSpan.FromMilliseconds((index * 1000.0 / screenHz) + (random.NextDouble() * 2) - 1))
            .Count(pacer.TryAccept);

        Assert.InRange(accepted, 29, 31);
    }

    [Fact]
    public void TryAccept_SlowerSource_SendsEveryFrame()
    {
        var pacer = new FramePacer(30, Tolerance);

        // Un vídeo de 24 fps: todos sus fotogramas caben.
        int accepted = Enumerable.Range(0, 24)
            .Select(index => TimeSpan.FromMilliseconds(index * 1000.0 / 24))
            .Count(pacer.TryAccept);

        Assert.Equal(24, accepted);
    }

    [Fact]
    public void TryAccept_AfterAPause_DoesNotBurst()
    {
        var pacer = new FramePacer(30, Tolerance);
        Assert.True(pacer.TryAccept(TimeSpan.Zero));

        // La ventana no cambia durante 1 s y luego vuelve a 60 fps: no se envía una ráfaga.
        Assert.True(pacer.TryAccept(TimeSpan.FromSeconds(1)));
        Assert.False(pacer.TryAccept(TimeSpan.FromSeconds(1) + TimeSpan.FromMilliseconds(16.7)));
        Assert.True(pacer.TryAccept(TimeSpan.FromSeconds(1) + TimeSpan.FromMilliseconds(33.4)));
    }
}
