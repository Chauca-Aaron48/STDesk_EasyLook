using System.Text.Json;
using STDesk.Server.Protocol;

namespace STDesk.Server.Tests;

public sealed class ProtocolTests
{
    [Fact]
    public void Deserialize_InvokeMessage_ReadsAllFields()
    {
        const string Json = """{"type":"invoke","action":"audio.setVolume","args":{"level":60},"requestId":"r1"}""";

        var message = JsonSerializer.Deserialize<ClientMessage>(Json, ProtocolJson.Options);

        var invoke = Assert.IsType<InvokeMessage>(message);
        Assert.Equal("audio.setVolume", invoke.Action);
        Assert.Equal("r1", invoke.RequestId);
        Assert.Equal(60, invoke.Args!.Value.GetProperty("level").GetInt32());
    }

    [Fact]
    public void Deserialize_TypeNotFirst_IsAccepted()
    {
        const string Json = """{"action":"media.next","type":"invoke"}""";

        var message = JsonSerializer.Deserialize<ClientMessage>(Json, ProtocolJson.Options);

        Assert.IsType<InvokeMessage>(message);
    }

    [Theory]
    [InlineData("""{"type":"invoke"}""")]
    [InlineData("""{"type":"unknownType","action":"media.next"}""")]
    [InlineData("""{"action":"media.next"}""")]
    public void Deserialize_InvalidMessage_Throws(string json)
    {
        Assert.ThrowsAny<Exception>(() => JsonSerializer.Deserialize<ClientMessage>(json, ProtocolJson.Options));
    }

    [Fact]
    public void Serialize_ServerMessage_IncludesTypeDiscriminator()
    {
        byte[] bytes = ProtocolJson.Serialize(new ResultMessage("r1", Ok: true));

        using JsonDocument document = JsonDocument.Parse(bytes);
        Assert.Equal("result", document.RootElement.GetProperty("type").GetString());
        Assert.Equal("r1", document.RootElement.GetProperty("requestId").GetString());
        Assert.False(document.RootElement.TryGetProperty("error", out _), "Null fields must be omitted");
    }
}
