using STDesk.Server.Security;

namespace STDesk.Server.Tests;

public sealed class PairedDeviceStoreTests : IDisposable
{
    private readonly TemporaryDirectory _directory = new();
    private readonly ManualTimeProvider _time = new();

    public void Dispose() => _directory.Dispose();

    [Fact]
    public void Authenticate_TokenOfAPairedDevice_ReturnsThatDevice()
    {
        PairedDeviceStore store = NewStore();
        (PairedDevice pixel, string pixelToken) = store.Add("Pixel 8");
        (PairedDevice tablet, string tabletToken) = store.Add("Tablet");

        Assert.Equal(pixel, store.Authenticate(pixelToken));
        Assert.Equal(tablet, store.Authenticate(tabletToken));
        Assert.Equal(2, store.Count);
    }

    [Fact]
    public void Authenticate_UnknownToken_ReturnsNull()
    {
        PairedDeviceStore store = NewStore();
        (_, string token) = store.Add("Pixel 8");

        Assert.Null(store.Authenticate("token-falso"));
        Assert.Null(store.Authenticate(token + "x"));
        Assert.Null(store.Authenticate(string.Empty));
    }

    [Fact]
    public void Add_StoresOnlyTheHashOfTheToken()
    {
        PairedDeviceStore store = NewStore();

        (PairedDevice device, string token) = store.Add("Pixel 8");

        Assert.NotEqual(token, device.TokenHash);
        Assert.DoesNotContain(token, device.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void Devices_SurviveARestart()
    {
        (_, string token) = NewStore().Add("Pixel 8");

        PairedDeviceStore reloaded = NewStore();

        Assert.Equal("Pixel 8", reloaded.Authenticate(token)?.Name);
    }

    [Fact]
    public void Clear_ForgetsEveryDevice_AlsoAfterARestart()
    {
        PairedDeviceStore store = NewStore();
        (_, string token) = store.Add("Pixel 8");

        store.Clear();

        Assert.Null(store.Authenticate(token));
        Assert.Equal(0, NewStore().Count);
    }

    [Fact]
    public void Remove_ForgetsOnlyThatDevice_AlsoAfterARestart()
    {
        PairedDeviceStore store = NewStore();
        (PairedDevice pixel, string pixelToken) = store.Add("Pixel 8");
        (PairedDevice tablet, string tabletToken) = store.Add("Tablet");

        Assert.True(store.Remove(pixel.Id));

        Assert.Null(store.Authenticate(pixelToken));
        Assert.Equal(tablet, store.Authenticate(tabletToken));
        Assert.False(store.Contains(pixel.Id));
        Assert.True(store.Contains(tablet.Id));

        PairedDeviceStore reloaded = NewStore();
        Assert.Null(reloaded.Authenticate(pixelToken));
        Assert.Equal("Tablet", reloaded.Authenticate(tabletToken)?.Name);
    }

    [Fact]
    public void Remove_UnknownDevice_ReturnsFalseAndKeepsTheRest()
    {
        PairedDeviceStore store = NewStore();
        store.Add("Pixel 8");

        Assert.False(store.Remove("no-existe"));
        Assert.Equal(1, store.Count);
    }

    [Fact]
    public void List_ReturnsTheDevicesFromOldestToNewest()
    {
        PairedDeviceStore store = NewStore();
        store.Add("Pixel 8");
        _time.Advance(TimeSpan.FromDays(1));
        store.Add("Tablet");

        Assert.Equal(["Pixel 8", "Tablet"], store.List().Select(device => device.Name));
    }

    [Fact]
    public void Load_CorruptFile_StartsEmpty()
    {
        Directory.CreateDirectory(_directory.Path);
        File.WriteAllBytes(_directory.File("devices.bin"), [1, 2, 3]);

        Assert.Equal(0, NewStore().Count);
    }

    private PairedDeviceStore NewStore() => new(_directory.File("devices.bin"), _time);
}
