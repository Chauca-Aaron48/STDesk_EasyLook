using STDesk.Integrations.Audio.Ports;

namespace STDesk.Integrations.Audio.Tests;

public sealed class AudioSourceFilterTests
{
    private static readonly AudioSessionInfo Spotify = new("Spotify", 50, IsMuted: false);
    private static readonly AudioSessionInfo BraveUpdate = new("BraveUpdate", 100, IsMuted: false);
    private static readonly AudioSessionInfo Brave = new("brave", 80, IsMuted: false);

    [Fact]
    public void FindSession_IgnoresCase()
    {
        Assert.Equal(Spotify, AudioSourceFilter.FindSession([Brave, Spotify], "SPOTIFY"));
    }

    [Fact]
    public void FindSession_PrefersAnExactMatchOverAPartialOne()
    {
        // "brave" está contenido en los dos nombres, pero solo uno es exactamente "brave".
        Assert.Equal(Brave, AudioSourceFilter.FindSession([BraveUpdate, Brave], "brave"));
    }

    [Fact]
    public void FindSession_FallsBackToAPartialMatch()
    {
        Assert.Equal(Spotify, AudioSourceFilter.FindSession([Brave, Spotify], "spot"));
    }

    [Fact]
    public void FindSession_WithoutMatches_ReturnsNull()
    {
        Assert.Null(AudioSourceFilter.FindSession([Brave, Spotify], "vlc"));
    }
}
