using System.Collections.Concurrent;
using System.Net.WebSockets;
using System.Text;
using STDesk.Core.Integrations;

namespace STDesk.Server.Tests;

/// <summary>Integración falsa con las acciones que el test quiera.</summary>
internal sealed class FakeIntegration : IIntegration
{
    public FakeIntegration(string id, params IntegrationAction[] actions)
    {
        Id = id;
        Actions = actions;
    }

    public string Id { get; }

    public string DisplayName => Id;

    public IReadOnlyList<IntegrationAction> Actions { get; }
}

/// <summary>
/// WebSocket en memoria: guarda lo que se envía y entrega fragmentos de entrada preparados.
/// Permite probar el servidor sin red.
/// </summary>
internal sealed class InMemoryWebSocket : WebSocket
{
    private readonly ConcurrentQueue<(byte[] Bytes, bool EndOfMessage)> _incoming = new();
    private WebSocketState _state = WebSocketState.Open;

    public ConcurrentQueue<string> SentMessages { get; } = new();

    public override WebSocketCloseStatus? CloseStatus => null;

    public override string? CloseStatusDescription => null;

    public override WebSocketState State => _state;

    public override string? SubProtocol => null;

    /// <summary>Prepara un mensaje entrante partido en trozos de <paramref name="chunkSize"/> bytes.</summary>
    public void EnqueueIncoming(string text, int chunkSize)
    {
        byte[] bytes = Encoding.UTF8.GetBytes(text);
        for (int offset = 0; offset < bytes.Length; offset += chunkSize)
        {
            int length = Math.Min(chunkSize, bytes.Length - offset);
            bool isLast = offset + length >= bytes.Length;
            _incoming.Enqueue((bytes[offset..(offset + length)], isLast));
        }
    }

    public override Task<WebSocketReceiveResult> ReceiveAsync(ArraySegment<byte> buffer, CancellationToken cancellationToken)
    {
        if (!_incoming.TryDequeue(out var fragment))
        {
            return Task.FromResult(new WebSocketReceiveResult(0, WebSocketMessageType.Close, true));
        }

        fragment.Bytes.CopyTo(buffer.AsSpan());
        return Task.FromResult(new WebSocketReceiveResult(fragment.Bytes.Length, WebSocketMessageType.Text, fragment.EndOfMessage));
    }

    public override Task SendAsync(
        ArraySegment<byte> buffer,
        WebSocketMessageType messageType,
        bool endOfMessage,
        CancellationToken cancellationToken)
    {
        SentMessages.Enqueue(Encoding.UTF8.GetString(buffer));
        return Task.CompletedTask;
    }

    public override Task CloseOutputAsync(WebSocketCloseStatus closeStatus, string? statusDescription, CancellationToken cancellationToken)
    {
        _state = WebSocketState.CloseSent;
        return Task.CompletedTask;
    }

    public override Task CloseAsync(WebSocketCloseStatus closeStatus, string? statusDescription, CancellationToken cancellationToken)
    {
        _state = WebSocketState.Closed;
        return Task.CompletedTask;
    }

    public override void Abort() => _state = WebSocketState.Aborted;

    public override void Dispose()
    {
    }
}

/// <summary>Reloj que solo avanza cuando el test lo pide.</summary>
internal sealed class ManualTimeProvider : TimeProvider
{
    private DateTimeOffset _now = new(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);

    public override DateTimeOffset GetUtcNow() => _now;

    public void Advance(TimeSpan delta) => _now += delta;
}

/// <summary>Carpeta temporal que se borra al terminar el test.</summary>
internal sealed class TemporaryDirectory : IDisposable
{
    public string Path { get; } = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "stdesk-tests-" + Guid.NewGuid().ToString("N"));

    public string File(string name) => System.IO.Path.Combine(Path, name);

    public void Dispose()
    {
        if (Directory.Exists(Path))
        {
            Directory.Delete(Path, recursive: true);
        }
    }
}
