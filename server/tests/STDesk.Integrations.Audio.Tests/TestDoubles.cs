using STDesk.Core.State;
using STDesk.Integrations.Audio.Ports;

namespace STDesk.Integrations.Audio.Tests;

/// <summary>Adaptador FALSO del volumen general: solo cuenta las teclas "pulsadas".</summary>
internal sealed class FakeVolumeController : IVolumeController
{
    public List<string> Pressed { get; } = [];

    public Task VolumeUpAsync(CancellationToken cancellationToken) => Press("up");

    public Task VolumeDownAsync(CancellationToken cancellationToken) => Press("down");

    public Task ToggleMuteAsync(CancellationToken cancellationToken) => Press("mute");

    private Task Press(string key)
    {
        Pressed.Add(key);
        return Task.CompletedTask;
    }
}

/// <summary>
/// Mezclador FALSO: guarda las apps en memoria y aplica de verdad los cambios, para que la
/// siguiente lectura los refleje (como haría Windows).
/// </summary>
internal sealed class FakeAudioSessionController : IAudioSessionController
{
    private readonly Dictionary<string, AudioSessionInfo> _sessions = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Si es true, la siguiente lectura falla (una sola vez).</summary>
    public bool FailNextRead { get; set; }

    /// <summary>Simula que la app se cierra justo antes de aplicar el cambio.</summary>
    public bool RejectChanges { get; set; }

    /// <summary>Cambios recibidos, para comprobarlos en los tests.</summary>
    public List<string> Changes { get; } = [];

    public void Add(params AudioSessionInfo[] sessions)
    {
        foreach (AudioSessionInfo session in sessions)
        {
            _sessions[session.App] = session;
        }
    }

    public Task<IReadOnlyList<AudioSessionInfo>> GetSessionsAsync(CancellationToken cancellationToken)
    {
        if (FailNextRead)
        {
            FailNextRead = false;
            throw new InvalidOperationException("Simulated audio failure");
        }

        IReadOnlyList<AudioSessionInfo> snapshot = _sessions.Values.ToList();
        return Task.FromResult(snapshot);
    }

    public Task<bool> SetVolumeAsync(string app, int level, CancellationToken cancellationToken) =>
        Apply(app, $"{app}: level {level}", session => session with { Level = level });

    public Task<bool> SetMuteAsync(string app, bool isMuted, CancellationToken cancellationToken) =>
        Apply(app, $"{app}: muted {isMuted}", session => session with { IsMuted = isMuted });

    private Task<bool> Apply(string app, string description, Func<AudioSessionInfo, AudioSessionInfo> change)
    {
        if (RejectChanges || !_sessions.TryGetValue(app, out AudioSessionInfo? session))
        {
            return Task.FromResult(false);
        }

        Changes.Add(description);
        _sessions[app] = change(session);
        return Task.FromResult(true);
    }
}

/// <summary>Publicador falso que guarda todo lo publicado.</summary>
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
