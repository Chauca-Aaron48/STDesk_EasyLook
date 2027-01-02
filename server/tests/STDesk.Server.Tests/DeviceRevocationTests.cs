using STDesk.Server.Hosting;
using STDesk.Server.Security;

namespace STDesk.Server.Tests;

/// <summary>Olvidar un solo móvil: buscarlo, cortar sus conexiones y el comando de consola.</summary>
public sealed class DeviceRevocationTests : IDisposable
{
    private static readonly DateTimeOffset PairedAt = new(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);

    private static readonly PairedDevice Pixel = new("1a2b3c4d5e6f", "Pixel 8", PairedAt, "hash1");
    private static readonly PairedDevice Tablet = new("9f8e7d6c5b4a", "Tablet", PairedAt, "hash2");
    private static readonly PairedDevice OtherPixel = new("1a2bffff0000", "pixel 8", PairedAt, "hash3");

    private readonly TemporaryDirectory _directory = new();
    private readonly PairedDeviceStore _store;
    private readonly DeviceConnections _connections = new();
    private readonly DeviceRevoker _revoker;

    public DeviceRevocationTests()
    {
        _store = new PairedDeviceStore(_directory.File("devices.bin"), new ManualTimeProvider());
        _revoker = new DeviceRevoker(_store, _connections);
    }

    public void Dispose() => _directory.Dispose();

    // ── DeviceSelector ──────────────────────────────────────────────────────

    [Theory]
    [InlineData("Pixel 8")]
    [InlineData("  PIXEL 8 ")]
    [InlineData("1a2b3c4d5e6f")]
    [InlineData("1a2b3c4d")]
    [InlineData("1A2B3")]
    public void Find_ByNameIdOrIdPrefix_ReturnsThatDevice(string query)
    {
        Assert.Equal([Pixel], DeviceSelector.Find([Pixel, Tablet], query));
    }

    [Fact]
    public void Find_SameNameTwice_ReturnsBothSoNothingIsForgotten()
    {
        Assert.Equal([Pixel, OtherPixel], DeviceSelector.Find([Pixel, Tablet, OtherPixel], "Pixel 8"));
    }

    [Fact]
    public void Find_SharedIdPrefix_ReturnsBoth()
    {
        Assert.Equal(2, DeviceSelector.Find([Pixel, OtherPixel], "1a2b").Count);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("1a2")] // demasiado corto para tomarlo como id
    [InlineData("iPhone")]
    public void Find_NoMatch_ReturnsEmpty(string query)
    {
        Assert.Empty(DeviceSelector.Find([Pixel, Tablet], query));
    }

    // ── DeviceConnections ───────────────────────────────────────────────────

    [Fact]
    public void AbortAll_ClosesOnlyTheConnectionsOfThatDevice()
    {
        int pixelAborts = 0, tabletAborts = 0;
        _connections.Register("pixel", () => pixelAborts++);
        _connections.Register("pixel", () => pixelAborts++);
        _connections.Register("tablet", () => tabletAborts++);

        Assert.Equal(2, _connections.AbortAll("pixel"));

        Assert.Equal(2, pixelAborts);
        Assert.Equal(0, tabletAborts);
        Assert.Equal(0, _connections.CountOf("pixel"));
        Assert.Equal(1, _connections.CountOf("tablet"));
    }

    [Fact]
    public void AFinishedRequest_IsNoLongerAborted()
    {
        bool aborted = false;
        IDisposable registration = _connections.Register("pixel", () => aborted = true);

        registration.Dispose();
        registration.Dispose(); // dos veces no rompe nada

        Assert.Equal(0, _connections.AbortAll("pixel"));
        Assert.False(aborted);
    }

    [Fact]
    public void RevokeAll_ForgetsEveryDeviceAndClosesEveryConnection()
    {
        (PairedDevice pixel, _) = _store.Add("Pixel 8");
        (PairedDevice tablet, _) = _store.Add("Tablet");
        int aborts = 0;
        _connections.Register(pixel.Id, () => aborts++);
        _connections.Register(tablet.Id, () => aborts++);

        _revoker.RevokeAll();

        Assert.Equal(0, _store.Count);
        Assert.Equal(2, aborts);
    }

    // ── --olvidar-dispositivo ───────────────────────────────────────────────

    [Fact]
    public void ForgetOne_ForgetsThatDeviceAndClosesItsConnections()
    {
        (PairedDevice pixel, _) = _store.Add("Pixel 8");
        (PairedDevice tablet, string tabletToken) = _store.Add("Tablet");
        bool aborted = false;
        _connections.Register(pixel.Id, () => aborted = true);
        var output = new StringWriter();

        bool forgotten = DeviceCommands.ForgetOne(_store, _revoker, "pixel 8", output);

        Assert.True(forgotten);
        Assert.True(aborted);
        Assert.Equal([tablet], _store.List());
        Assert.Equal(tablet, _store.Authenticate(tabletToken));
        Assert.Contains("Forgot Pixel 8", output.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void ForgetOne_UnknownDevice_ForgetsNothingAndShowsTheList()
    {
        _store.Add("Pixel 8");
        var output = new StringWriter();

        Assert.False(DeviceCommands.ForgetOne(_store, _revoker, "iPhone", output));

        Assert.Equal(1, _store.Count);
        Assert.Contains("Pixel 8", output.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void ForgetOne_AmbiguousName_ForgetsNothingAndShowsTheIds()
    {
        (PairedDevice first, _) = _store.Add("Pixel 8");
        (PairedDevice second, _) = _store.Add("Pixel 8");
        var output = new StringWriter();

        Assert.False(DeviceCommands.ForgetOne(_store, _revoker, "Pixel 8", output));

        Assert.Equal(2, _store.Count);
        Assert.Contains(DeviceSelector.ShortId(first), output.ToString(), StringComparison.Ordinal);
        Assert.Contains(DeviceSelector.ShortId(second), output.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void PrintList_ShowsTheShortIdAndNameOfEachDevice()
    {
        (PairedDevice pixel, _) = _store.Add("Pixel 8");
        var output = new StringWriter();

        DeviceCommands.PrintList(_store.List(), output);

        Assert.Contains($"{DeviceSelector.ShortId(pixel)}  Pixel 8", output.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void PrintList_NoDevices_ExplainsHowToPair()
    {
        var output = new StringWriter();

        DeviceCommands.PrintList([], output);

        Assert.Contains(StartupArguments.PairFlag, output.ToString(), StringComparison.Ordinal);
    }
}
