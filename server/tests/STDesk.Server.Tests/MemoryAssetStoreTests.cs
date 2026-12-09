using System.Globalization;
using System.Text;
using STDesk.Server.Assets;

namespace STDesk.Server.Tests;

public sealed class MemoryAssetStoreTests
{
    private readonly MemoryAssetStore _store = new();

    [Fact]
    public void Add_SameContent_ReturnsSameId()
    {
        string first = _store.Add(Bytes("portada"), "image/png");
        string second = _store.Add(Bytes("portada"), "image/png");

        Assert.Equal(first, second);
        Assert.NotEqual(first, _store.Add(Bytes("otra portada"), "image/png"));
    }

    [Fact]
    public void TryGet_ReturnsTheStoredAsset()
    {
        string id = _store.Add(Bytes("portada"), "image/jpeg");

        Assert.True(_store.TryGet(id, out Asset? asset));
        Assert.Equal("portada", Encoding.UTF8.GetString(asset!.Content));
        Assert.Equal("image/jpeg", asset.ContentType);
        Assert.False(_store.TryGet("no-existe", out _));
    }

    [Fact]
    public void Add_BeyondCapacity_DiscardsTheOldest()
    {
        string oldest = _store.Add(Bytes("0"), "image/png");
        for (int index = 1; index <= MemoryAssetStore.Capacity; index++)
        {
            _store.Add(Bytes(index.ToString(CultureInfo.InvariantCulture)), "image/png");
        }

        Assert.False(_store.TryGet(oldest, out _));
        Assert.True(_store.TryGet(_store.Add(Bytes("1"), "image/png"), out _));
    }

    private static byte[] Bytes(string text) => Encoding.UTF8.GetBytes(text);
}
