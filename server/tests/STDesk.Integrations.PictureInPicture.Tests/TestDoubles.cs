using System.Runtime.CompilerServices;
using STDesk.Core.State;
using STDesk.Core.Video;
using STDesk.Integrations.PictureInPicture.Ports;

namespace STDesk.Integrations.PictureInPicture.Tests;

/// <summary>Buscador FALSO: devuelve la ventana que prepare el test.</summary>
internal sealed class FakeWindowFinder : IPipWindowFinder
{
    public PipWindow? Window { get; set; }

    public int Calls { get; private set; }

    /// <summary>Si no es null, se ejecuta en cada búsqueda (p. ej. para cancelar el bucle).</summary>
    public Action<int>? OnFind { get; set; }

    public PipWindow? Find()
    {
        Calls++;
        OnFind?.Invoke(Calls);
        return Window;
    }
}

/// <summary>Captura FALSA: emite los fotogramas preparados y termina.</summary>
internal sealed class FakeWindowCapture : IWindowCapture
{
    public List<VideoFrame> Frames { get; } = [];

    public List<nint> CapturedWindows { get; } = [];

    public async IAsyncEnumerable<VideoFrame> CaptureAsync(
        nint window,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        CapturedWindows.Add(window);
        foreach (VideoFrame frame in Frames)
        {
            cancellationToken.ThrowIfCancellationRequested();
            await Task.Yield();
            yield return frame;
        }
    }
}

/// <summary>Ocultador FALSO: registra qué ventanas están ocultas y cuáles se rescataron.</summary>
internal sealed class FakeWindowHider : IWindowHider
{
    public List<nint> Hidden { get; } = [];

    public List<nint> Restored { get; } = [];

    public List<nint> Rescued { get; } = [];

    public IDisposable Hide(nint window)
    {
        Hidden.Add(window);
        return new Restore(() => Restored.Add(window));
    }

    public void BringBackIfStranded(nint window) => Rescued.Add(window);

    private sealed class Restore(Action onDispose) : IDisposable
    {
        public void Dispose() => onDispose();
    }
}

/// <summary>Publicador FALSO: guarda lo publicado.</summary>
internal sealed class RecordingStatePublisher : IStatePublisher
{
    public List<(string Topic, object Data)> Published { get; } = [];

    public void Publish(string topic, object data) => Published.Add((topic, data));
}
