using System.Text.Json;
using System.Text.Json.Nodes;
using STDesk.Integrations.Discord.Ports;
using STDesk.Integrations.Discord.Rpc;

namespace STDesk.Integrations.Discord.Tests;

public class DiscordRpcClientTests
{
    private static readonly TimeSpan Limit = TimeSpan.FromSeconds(5);

    [Fact]
    public async Task HandshakeAsync_ReturnsTheReadyUser()
    {
        var connection = new FakeDiscordConnection();
        await using var client = new DiscordRpcClient(connection);

        JsonElement user = await client.HandshakeAsync("123", CancellationToken.None).WaitAsync(Limit);

        Assert.Equal("me", user.GetProperty("id").GetString());
    }

    [Fact]
    public async Task HandshakeAsync_DiscordCloses_ThrowsWithItsReason()
    {
        var connection = new FakeDiscordConnection();
        connection.PushFrame(DiscordOpcode.Close, """{ "code": 4000, "message": "Invalid Client ID" }""");
        await using var client = new DiscordRpcClient(connection);

        // El READY del falso llega después del cierre, que es lo primero que se lee.
        DiscordRpcException exception = await Assert.ThrowsAsync<DiscordRpcException>(
            () => client.HandshakeAsync("bad", CancellationToken.None).WaitAsync(Limit));

        Assert.Equal(4000, exception.Code);
        Assert.Equal("Invalid Client ID", exception.Message);
    }

    [Fact]
    public async Task SendCommandAsync_ReturnsTheResponseData()
    {
        var connection = new FakeDiscordConnection();
        connection.Responses["GET_VOICE_SETTINGS"] = _ => new JsonObject { ["mute"] = true };
        await using var client = new DiscordRpcClient(connection);
        await client.HandshakeAsync("123", CancellationToken.None).WaitAsync(Limit);

        JsonElement data = await client.SendCommandAsync("GET_VOICE_SETTINGS", null, CancellationToken.None, timeout: Limit);

        Assert.True(data.GetProperty("mute").GetBoolean());
        JsonObject sent = Assert.Single(connection.SentCommands("GET_VOICE_SETTINGS"));
        Assert.False(string.IsNullOrEmpty((string?)sent["nonce"]));
    }

    [Fact]
    public async Task SendCommandAsync_Error_ThrowsDiscordRpcException()
    {
        var connection = new FakeDiscordConnection();
        connection.Errors["AUTHENTICATE"] = (4009, "Invalid OAuth2 access token");
        await using var client = new DiscordRpcClient(connection);
        await client.HandshakeAsync("123", CancellationToken.None).WaitAsync(Limit);

        DiscordRpcException exception = await Assert.ThrowsAsync<DiscordRpcException>(
            () => client.SendCommandAsync("AUTHENTICATE", null, CancellationToken.None, timeout: Limit));

        Assert.Equal(4009, exception.Code);
    }

    [Fact]
    public async Task SendCommandAsync_NoAnswer_TimesOut()
    {
        var connection = new FakeDiscordConnection();
        connection.Unanswered.Add("AUTHORIZE");
        await using var client = new DiscordRpcClient(connection);
        await client.HandshakeAsync("123", CancellationToken.None).WaitAsync(Limit);

        await Assert.ThrowsAsync<TimeoutException>(
            () => client.SendCommandAsync("AUTHORIZE", null, CancellationToken.None, timeout: TimeSpan.FromMilliseconds(50)));
    }

    [Fact]
    public async Task SubscribeAsync_SendsTheEventName()
    {
        var connection = new FakeDiscordConnection();
        await using var client = new DiscordRpcClient(connection);
        await client.HandshakeAsync("123", CancellationToken.None).WaitAsync(Limit);

        await client.SubscribeAsync("SPEAKING_START", new JsonObject { ["channel_id"] = "c1" }, CancellationToken.None);

        JsonObject sent = Assert.Single(connection.SentCommands("SUBSCRIBE"));
        Assert.Equal("SPEAKING_START", (string?)sent["evt"]);
        Assert.Equal("c1", (string?)sent["args"]!["channel_id"]);
    }

    [Fact]
    public async Task Events_DeliversDispatchedEvents()
    {
        var connection = new FakeDiscordConnection();
        await using var client = new DiscordRpcClient(connection);
        await client.HandshakeAsync("123", CancellationToken.None).WaitAsync(Limit);

        connection.PushEvent("SPEAKING_START", new JsonObject { ["user_id"] = "u2" });
        RpcEvent rpcEvent = await client.Events.ReadAsync().AsTask().WaitAsync(Limit);

        Assert.Equal("SPEAKING_START", rpcEvent.Name);
        Assert.Equal("u2", rpcEvent.Data.GetProperty("user_id").GetString());
    }

    [Fact]
    public async Task Ping_IsAnsweredWithPong()
    {
        var connection = new FakeDiscordConnection();
        await using var client = new DiscordRpcClient(connection);
        await client.HandshakeAsync("123", CancellationToken.None).WaitAsync(Limit);

        connection.PushFrame(DiscordOpcode.Ping, """{ "n": 1 }""");
        // Un evento después del ping: cuando llega, el ping ya se procesó.
        connection.PushEvent("VOICE_SETTINGS_UPDATE", new JsonObject());
        await client.Events.ReadAsync().AsTask().WaitAsync(Limit);

        ReadOnlyMemory<byte> pong = Assert.Single(connection.Pongs);
        Assert.Equal("""{ "n": 1 }""", System.Text.Encoding.UTF8.GetString(pong.Span));
    }

    [Fact]
    public async Task ConnectionLost_CompletesEventsWithIOException()
    {
        var connection = new FakeDiscordConnection();
        await using var client = new DiscordRpcClient(connection);
        await client.HandshakeAsync("123", CancellationToken.None).WaitAsync(Limit);

        connection.Close();

        await Assert.ThrowsAsync<IOException>(async () =>
        {
            await foreach (RpcEvent _ in client.Events.ReadAllAsync().WithCancellation(CancellationToken.None))
            {
            }
        }).WaitAsync(Limit);
    }
}
