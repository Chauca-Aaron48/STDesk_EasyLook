namespace STDesk.Integrations.PictureInPicture.Tests;

public class PipWindowRulesTests
{
    private static readonly WindowCandidate BravePip = new(
        ProcessName: "brave",
        Title: "Imagen en imagen",
        IsVisible: true,
        IsMinimized: false,
        IsCloaked: false,
        IsTopmost: true,
        Width: 480,
        Height: 270);

    [Fact]
    public void IsPictureInPicture_TopmostBrowserWindowWithTitle_IsAccepted() =>
        Assert.True(PipWindowRules.IsPictureInPicture(BravePip));

    [Theory]
    [InlineData("BRAVE")]
    [InlineData("chrome")]
    [InlineData("msedge")]
    [InlineData("firefox")]
    public void IsPictureInPicture_AnySupportedBrowser_IsAccepted(string processName) =>
        Assert.True(PipWindowRules.IsPictureInPicture(BravePip with { ProcessName = processName }));

    [Fact]
    public void IsPictureInPicture_NotABrowser_IsRejected() =>
        Assert.False(PipWindowRules.IsPictureInPicture(BravePip with { ProcessName = "discord" }));

    [Fact]
    public void IsPictureInPicture_NormalBrowserWindow_IsRejected() =>
        Assert.False(PipWindowRules.IsPictureInPicture(BravePip with { IsTopmost = false }));

    [Fact]
    public void IsPictureInPicture_WithoutTitle_IsRejected() =>
        Assert.False(PipWindowRules.IsPictureInPicture(BravePip with { Title = " " }));

    [Fact]
    public void IsPictureInPicture_SmallBubble_IsRejected() =>
        Assert.False(PipWindowRules.IsPictureInPicture(BravePip with { Width = 120, Height = 60 }));

    [Fact]
    public void IsPictureInPicture_HiddenOrMinimized_IsRejected()
    {
        Assert.False(PipWindowRules.IsPictureInPicture(BravePip with { IsVisible = false }));
        Assert.False(PipWindowRules.IsPictureInPicture(BravePip with { IsMinimized = true }));
        Assert.False(PipWindowRules.IsPictureInPicture(BravePip with { IsCloaked = true }));
    }
}
