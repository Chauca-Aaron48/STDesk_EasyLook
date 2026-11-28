using STDesk.Core.State;
using STDesk.Integrations.Media.Ports;

namespace STDesk.Integrations.Media.Tests;

/// <summary>
/// Adaptador FALSO del puerto <see cref="IMediaController"/>: no toca Windows ni Spotify.
/// Registra las llamadas recibidas y devuelve respuestas preparadas por el test.
/// </summary>
internal sealed class FakeMediaController : IMediaController
{
    // null en la cola = "simular un fallo en esta lectura".
    private readonly Queue<NowPlaying?> _responses = new();
    private NowPlaying _lastResponse = NowPlaying.Nothing;

    public List<string> Calls { get; } = [];

    public void EnqueueNowPlaying(NowPlaying nowPlaying) => _responses.Enqueue(nowPlaying);

    public void EnqueueFailure() => _responses.Enqueue(null);

    public Task<NowPlaying> GetNowPlayingAsync(CancellationToken cancellationToken)
    {
        // Cuando se acaban las respuestas preparadas, repite la última.
        if (_responses.TryDequeue(out NowPlaying? next))
        {
            _lastResponse = next ?? throw new InvalidOperationException("Simulated media session failure");
        }

        return Task.FromResult(_lastResponse);
    }

    public Task TogglePlayPauseAsync(CancellationToken cancellationToken) => Record(nameof(TogglePlayPauseAsync));

    public Task NextTrackAsync(CancellationToken cancellationToken) => Record(nameof(NextTrackAsync));

    public Task PreviousTrackAsync(CancellationToken cancellationToken) => Record(nameof(PreviousTrackAsync));

    private Task Record(string call)
    {
        Calls.Add(call);
        return Task.CompletedTask;
    }
}

/// <summary>Publicador falso que guarda todo lo publicado para poder comprobarlo.</summary>
internal sealed class RecordingStatePublisher : IStatePublisher
{
    public List<(string Topic, object Data)> Published { get; } = [];

    /// <summary>Se invoca tras cada publicación con el total acumulado.</summary>
    public Action<int>? OnPublished { get; set; }

    public void Publish(string topic, object data)
    {
        Published.Add((topic, data));
        OnPublished?.Invoke(Published.Count);
    }
}
