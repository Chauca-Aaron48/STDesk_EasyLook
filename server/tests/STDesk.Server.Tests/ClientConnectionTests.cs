using System.Text;
using STDesk.Server.Connections;

namespace STDesk.Server.Tests;

public sealed class ClientConnectionTests
{
    [Fact]
    public async Task ReceiveAsync_ReassemblesFragmentedMessage()
    {
        const string Json = """{"type":"invoke","action":"media.next"}""";
        var socket = new InMemoryWebSocket();
        socket.EnqueueIncoming(Json, chunkSize: 5);
        var connection = new ClientConnection(socket, "test-client");

        ReceivedMessage received = await connection.ReceiveAsync(maxMessageBytes: 1024, CancellationToken.None);

        Assert.Equal(ReceiveStatus.Message, received.Status);
        Assert.Equal(Json, Encoding.UTF8.GetString(received.Payload.Span));
    }

    [Fact]
    public async Task ReceiveAsync_MessageOverLimit_ReturnsTooLarge()
    {
        var socket = new InMemoryWebSocket();
        socket.EnqueueIncoming(new string('x', 2000), chunkSize: 500);
        var connection = new ClientConnection(socket, "test-client");

        ReceivedMessage received = await connection.ReceiveAsync(maxMessageBytes: 1024, CancellationToken.None);

        Assert.Equal(ReceiveStatus.TooLarge, received.Status);
    }
}
