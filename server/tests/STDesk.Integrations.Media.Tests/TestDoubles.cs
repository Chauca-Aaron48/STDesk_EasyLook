using STDesk.Core.Assets;
using STDesk.Core.State;
using STDesk.Integrations.Media.Ports;

namespace STDesk.Integrations.Media.Tests;

/// <summary>
/// Adaptador FALSO del puerto <see cref="IMediaController"/>: no toca Windows ni Spotify.
/// Registra los comandos recibidos y devuelve las sesiones preparadas por el test.
/// </summary>
internal sealed class FakeMediaController : IMediaController
{
    // null en la cola = "simular un fallo en esta lectura".
    private readonly Queue<IReadOnlyList<MediaSessionInfo>?> _responses = new();
    private IReadOnlyList<MediaSessionInfo> _lastResponse = [];

    /// <summary>Comandos recibidos, con la app destino (null = sesión actual).</summary>
    public List<(MediaCommand Command, string? SourceApp)> Commands { get; } = [];

    /// <summary>Lo que devuelve <see cref="SendAsync"/> cuando se indica una app concreta.</summary>
    public bool AcceptsCommands { get; set; } = true;

    public Task? ChangeSignal { get; set; }

    public Task WaitForChangeAsync(TimeSpan maxWait, CancellationToken cancellationToken) =>
        ChangeSignal?.WaitAsync(cancellationToken) ?? Task.Delay(maxWait, cancellationToken);

    /// <summary>Prepara la siguiente respuesta de <see cref="GetSessionsAsync"/>.</summary>
    public void EnqueueSessions(params MediaSessionInfo[] sessions) => _responses.Enqueue(sessions);

    public void EnqueueFailure() => _responses.Enqueue(null);

    public Task<IReadOnlyList<MediaSessionInfo>> GetSessionsAsync(CancellationToken cancellationToken)
    {
        // Cuando se acaban las respuestas preparadas, repite la última.
        if (_responses.TryDequeue(out IReadOnlyList<MediaSessionInfo>? next))
        {
            _lastResponse = next ?? throw new InvalidOperationException("Simulated media session failure");
        }

        return Task.FromResult(_lastResponse);
    }

    public Task<bool> SendAsync(MediaCommand command, string? sourceApp, CancellationToken cancellationToken)
    {
        Commands.Add((command, sourceApp));
        return Task.FromResult(sourceApp is null || AcceptsCommands);
    }

    /// <summary>Carátula que devuelve cada app (por SourceApp exacto); las que no estén, ninguna.</summary>
    public Dictionary<string, MediaArtwork> Artwork { get; } = [];

    /// <summary>Apps de las que se ha pedido la carátula, en orden.</summary>
    public List<string> ArtworkRequests { get; } = [];

    public Task<MediaArtwork?> GetArtworkAsync(string sourceApp, CancellationToken cancellationToken)
    {
        ArtworkRequests.Add(sourceApp);
        return Task.FromResult(Artwork.GetValueOrDefault(sourceApp));
    }
}

/// <summary>Almacén falso: el id es el texto de la imagen, para que los tests lo puedan predecir.</summary>
internal sealed class FakeAssetStore : IAssetStore
{
    public string Add(byte[] content, string contentType) => System.Text.Encoding.UTF8.GetString(content);
}

/// <summary>Publicador falso que guarda todo lo publicado para poder comprobarlo.</summary>
internal sealed class RecordingStatePublisher : IStatePublisher
{
    public List<(string Topic, object Data)> Published { get; } = [];

    /// <summary>Se invoca tras cada publicación con el total acumulado.</summary>
    public Action<int>? OnPublished { get; set; }

    /// <summary>Lo publicado en un topic concreto, en orden.</summary>
    public IEnumerable<object> PublishedTo(string topic) =>
        Published.Where(entry => entry.Topic == topic).Select(entry => entry.Data);

    private readonly List<(string Topic, Action<object> Handler)> _topicHandlers = [];

    /// <summary>Ejecuta <paramref name="handler"/> con cada valor que se publique en ese topic.</summary>
    public void OnPublishedTo(string topic, Action<object> handler) => _topicHandlers.Add((topic, handler));

    public void Publish(string topic, object data)
    {
        Published.Add((topic, data));
        foreach ((string handlerTopic, Action<object> handler) in _topicHandlers)
        {
            if (handlerTopic == topic)
            {
                handler(data);
            }
        }

        OnPublished?.Invoke(Published.Count);
    }
}
