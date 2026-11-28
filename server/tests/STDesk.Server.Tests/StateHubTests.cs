using System.Net.WebSockets;
using System.Text.Json;
using STDesk.Server.Connections;
using STDesk.Server.State;

namespace STDesk.Server.Tests;

public sealed class StateHubTests
{
    private readonly StateHub _stateHub = new(new ConnectionManager());

    [Fact]
    public async Task Publish_IdenticalValue_IsSentOnlyOnce()
    {
        var socket = new InMemoryWebSocket();
        ClientConnection client = Connect(socket);

        _stateHub.Publish("media.nowPlaying", new { title = "A" });
        _stateHub.Publish("media.nowPlaying", new { title = "A" });
        _stateHub.Publish("media.nowPlaying", new { title = "B" });
        await client.CloseAsync(WebSocketCloseStatus.NormalClosure, "done");

        string[] titles = [.. socket.SentMessages.Select(ReadTitle)];
        Assert.Equal(["A", "B"], titles);
    }

    [Fact]
    public async Task AttachClient_ReceivesSnapshotOfKnownStates()
    {
        _stateHub.Publish("media.nowPlaying", new { title = "Already playing" });

        var socket = new InMemoryWebSocket();
        ClientConnection client = Connect(socket);
        await client.CloseAsync(WebSocketCloseStatus.NormalClosure, "done");

        string message = Assert.Single(socket.SentMessages);
        using JsonDocument document = JsonDocument.Parse(message);
        Assert.Equal("state", document.RootElement.GetProperty("type").GetString());
        Assert.Equal("media.nowPlaying", document.RootElement.GetProperty("topic").GetString());
        Assert.Equal("Already playing", ReadTitle(message));
    }

    private ClientConnection Connect(InMemoryWebSocket socket)
    {
        var client = new ClientConnection(socket, "test-client");
        client.StartSending(CancellationToken.None);
        _stateHub.AttachClient(client);
        return client;
    }

    private static string ReadTitle(string stateMessageJson)
    {
        using JsonDocument document = JsonDocument.Parse(stateMessageJson);
        return document.RootElement.GetProperty("data").GetProperty("title").GetString()
            ?? throw new InvalidOperationException("State message without title");
    }
}
