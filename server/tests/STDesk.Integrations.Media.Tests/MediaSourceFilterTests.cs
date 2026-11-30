using STDesk.Integrations.Media.Ports;

namespace STDesk.Integrations.Media.Tests;

/// <summary>Tests de la regla del filtro de app (protocol/PROTOCOL.md → "Filtro de app").</summary>
public sealed class MediaSourceFilterTests
{
    private static MediaSessionInfo Session(string sourceApp, bool isCurrent = false) =>
        new(sourceApp, "Title", "Artist", "", IsPlaying: true, isCurrent);

    [Fact]
    public void FindSession_MatchesPartOfTheIdentifierIgnoringCase()
    {
        MediaSessionInfo spotify = Session("SpotifyAB.SpotifyMusic_zpdnekdrzrea0!Spotify");

        MediaSessionInfo? found = MediaSourceFilter.FindSession([Session("Brave"), spotify], "spotify");

        Assert.Equal(spotify, found);
    }

    [Fact]
    public void FindSession_PrefersTheCurrentSessionWhenSeveralMatch()
    {
        MediaSessionInfo firstWindow = Session("Brave");
        MediaSessionInfo currentWindow = Session("Brave", isCurrent: true);

        MediaSessionInfo? found = MediaSourceFilter.FindSession([firstWindow, currentWindow], "brave");

        Assert.Same(currentWindow, found);
    }

    [Fact]
    public void FindSession_ReturnsTheFirstMatchWhenNoneIsCurrent()
    {
        MediaSessionInfo first = Session("Brave");

        MediaSessionInfo? found = MediaSourceFilter.FindSession([first, Session("Brave")], "brave");

        Assert.Same(first, found);
    }

    [Fact]
    public void FindSession_ReturnsNullWhenNothingMatches()
    {
        Assert.Null(MediaSourceFilter.FindSession([Session("Brave")], "spotify"));
    }
}
