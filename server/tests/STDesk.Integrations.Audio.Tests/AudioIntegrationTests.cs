using System.Text.Json;
using Microsoft.Extensions.Logging.Abstractions;
using STDesk.Core.Integrations;
using STDesk.Integrations.Audio.Ports;

namespace STDesk.Integrations.Audio.Tests;

/// <summary>
/// Tests de la lógica de la integración de audio, con un mezclador falso.
/// Patrón Arrange / Act / Assert: preparar, ejecutar, comprobar.
/// </summary>
public sealed class AudioIntegrationTests : IDisposable
{
    private static readonly AudioSessionInfo Spotify = new("Spotify", 45, IsMuted: false);
    private static readonly AudioSessionInfo Brave = new("brave", 100, IsMuted: true);

    private readonly FakeVolumeController _systemVolume = new();
    private readonly FakeAudioSessionController _sessions = new();
    private readonly RecordingStatePublisher _statePublisher = new();
    private readonly AudioIntegration _integration;

    public AudioIntegrationTests()
    {
        _sessions.Add(Spotify, Brave);
        _integration = new AudioIntegration(
            _systemVolume, _sessions, _statePublisher, NullLogger<AudioIntegration>.Instance);
    }

    public void Dispose() => _integration.Dispose();

    // ── Volumen general (sin "source") ──────────────────────────────────────

    [Theory]
    [InlineData("volumeUp", "up")]
    [InlineData("volumeDown", "down")]
    [InlineData("toggleMute", "mute")]
    public async Task Action_WithoutSource_UsesTheSystemVolumeKeys(string actionName, string expectedKey)
    {
        await InvokeAsync(actionName, arguments: null);

        Assert.Equal([expectedKey], _systemVolume.Pressed);
        Assert.Empty(_sessions.Changes);
    }

    // ── Volumen de una app (con "source") ───────────────────────────────────

    [Theory]
    [InlineData("volumeUp", "Spotify: level 50")]
    [InlineData("volumeDown", "Spotify: level 40")]
    public async Task VolumeStep_WithSource_ChangesOnlyThatAppInSteps(string actionName, string expectedChange)
    {
        // "SPOTIFY" en mayúsculas: el cambio se aplica con el nombre exacto, "Spotify".
        await InvokeAsync(actionName, """{ "source": "SPOTIFY" }""");

        Assert.Equal([expectedChange], _sessions.Changes);
        Assert.Empty(_systemVolume.Pressed);
    }

    [Theory]
    [InlineData(98, "volumeUp", 100)]
    [InlineData(3, "volumeDown", 0)]
    public async Task VolumeStep_StaysBetween0And100(int initialLevel, string actionName, int expectedLevel)
    {
        _sessions.Add(Spotify with { Level = initialLevel });

        await InvokeAsync(actionName, """{ "source": "spotify" }""");

        Assert.Equal([$"Spotify: level {expectedLevel}"], _sessions.Changes);
    }

    [Fact]
    public async Task ToggleMute_WithSource_FlipsThatAppOnly()
    {
        // Brave empieza silenciado: al alternar, deja de estarlo.
        await InvokeAsync("toggleMute", """{ "source": "brave" }""");

        Assert.Equal(["brave: muted False"], _sessions.Changes);
    }

    [Fact]
    public async Task SetVolume_SetsTheExactLevel()
    {
        await InvokeAsync("setVolume", """{ "source": "spotify", "level": 72 }""");

        Assert.Equal(["Spotify: level 72"], _sessions.Changes);
    }

    [Theory]
    [InlineData("""{ "level": 50 }""")] // sin source
    [InlineData("""{ "source": "spotify" }""")] // sin level
    [InlineData("""{ "source": "spotify", "level": -1 }""")]
    [InlineData("""{ "source": "spotify", "level": 101 }""")]
    [InlineData("""{ "source": "spotify", "level": 50.5 }""")]
    [InlineData("""{ "source": "spotify", "level": "50" }""")]
    [InlineData("""{ "source": 42, "level": 50 }""")]
    public async Task SetVolume_WithInvalidArguments_FailsWithoutChangingAnything(string arguments)
    {
        await Assert.ThrowsAsync<IntegrationActionException>(() => InvokeAsync("setVolume", arguments));

        Assert.Empty(_sessions.Changes);
    }

    [Theory]
    [InlineData("volumeUp")]
    [InlineData("toggleMute")]
    public async Task Action_WithSourceOfAnAppWithoutAudio_Fails(string actionName)
    {
        var exception = await Assert.ThrowsAsync<IntegrationActionException>(
            () => InvokeAsync(actionName, """{ "source": "vlc" }"""));

        // Error claro y nada tocado: ni otra app ni el volumen general.
        Assert.Equal("No audio session for 'vlc'.", exception.Message);
        Assert.Empty(_sessions.Changes);
        Assert.Empty(_systemVolume.Pressed);
    }

    [Fact]
    public async Task Action_WhenTheAppClosesBeforeTheChange_Fails()
    {
        _sessions.RejectChanges = true;

        await Assert.ThrowsAsync<IntegrationActionException>(
            () => InvokeAsync("setVolume", """{ "source": "spotify", "level": 10 }"""));
    }

    [Fact]
    public async Task Action_WithSource_PublishesTheNewStateRightAway()
    {
        await InvokeAsync("setVolume", """{ "source": "spotify", "level": 72 }""");

        // Sin esperar al bucle de fondo: la barra del móvil se actualiza al momento.
        var state = (AudioSessionsState)_statePublisher.Published.Single().Data;
        Assert.Contains(Spotify with { Level = 72 }, state.Sessions);
    }

    // ── Bucle de estado ─────────────────────────────────────────────────────

    [Fact]
    public async Task RunAsync_PublishesTheSessionsOnlyWhenTheyChange()
    {
        // Arrange: la primera publicación ocurre al arrancar; tras ella se cambia un volumen
        // "desde el mezclador de Windows".
        _statePublisher.OnPublished = count =>
        {
            if (count == 1)
            {
                _sessions.Add(Spotify with { Level = 10 });
            }
        };

        // Act: espera a la segunda publicación (el bucle sondea cada segundo).
        await RunUntilPublishedAsync(expectedCount: 2);

        // Assert: dos publicaciones (antes y después del cambio), ninguna repetida.
        Assert.All(_statePublisher.Published, entry => Assert.Equal(AudioIntegration.SessionsTopic, entry.Topic));
        var last = (AudioSessionsState)_statePublisher.Published[^1].Data;
        Assert.Contains(Spotify with { Level = 10 }, last.Sessions);
    }

    [Fact]
    public async Task RunAsync_KeepsRunningAfterAReadFailure()
    {
        _sessions.FailNextRead = true;

        await RunUntilPublishedAsync(expectedCount: 1);

        var state = (AudioSessionsState)_statePublisher.Published.Single().Data;
        Assert.Equal(2, state.Sessions.Count);
    }

    // ── Utilidades ──────────────────────────────────────────────────────────

    /// <summary>Ejecuta una acción como lo haría el núcleo, con argumentos JSON opcionales.</summary>
    private Task InvokeAsync(string actionName, string? arguments)
    {
        IntegrationAction action = _integration.Actions.Single(candidate => candidate.Name == actionName);
        JsonElement? parsedArguments = arguments is null ? null : JsonDocument.Parse(arguments).RootElement;
        return action.Handler(parsedArguments, CancellationToken.None);
    }

    /// <summary>Ejecuta el bucle de fondo y lo cancela al alcanzar N publicaciones.</summary>
    private async Task RunUntilPublishedAsync(int expectedCount)
    {
        using var cancellation = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        Action<int>? previous = _statePublisher.OnPublished;
        _statePublisher.OnPublished = count =>
        {
            previous?.Invoke(count);
            if (count >= expectedCount)
            {
                cancellation.Cancel();
            }
        };

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => _integration.RunAsync(cancellation.Token));
    }
}
