using System.Text.Json;
using Microsoft.Extensions.Logging.Abstractions;
using STDesk.Core.Integrations;
using STDesk.Integrations.Media.Ports;

namespace STDesk.Integrations.Media.Tests;

/// <summary>
/// Tests de la lógica de la integración de media, usando adaptadores falsos.
/// Patrón Arrange / Act / Assert: preparar, ejecutar, comprobar.
/// </summary>
public sealed class MediaIntegrationTests
{
    private const string SpotifyId = "SpotifyAB.SpotifyMusic_zpdnekdrzrea0!Spotify";

    private static readonly MediaSessionInfo Spotify = new(SpotifyId, "Song A", "Artist A", "Album", IsPlaying: true, IsCurrent: true);
    private static readonly MediaSessionInfo SpotifyOtherSong = Spotify with { Title = "Song B" };
    private static readonly MediaSessionInfo Brave = new("Brave", "Video", "Channel", "", IsPlaying: false, IsCurrent: false);

    private readonly FakeMediaController _mediaController = new();
    private readonly RecordingStatePublisher _statePublisher = new();

    // ── Acciones ────────────────────────────────────────────────────────────

    [Theory]
    [InlineData("playPause", MediaCommand.TogglePlayPause)]
    [InlineData("next", MediaCommand.NextTrack)]
    [InlineData("previous", MediaCommand.PreviousTrack)]
    public async Task Action_WithoutSource_SendsToCurrentSession(string actionName, MediaCommand expectedCommand)
    {
        // Act
        await InvokeAsync(actionName, arguments: null);

        // Assert: null = sesión actual (con respaldo de teclas en el adaptador real).
        Assert.Equal([(expectedCommand, (string?)null)], _mediaController.Commands);
    }

    [Fact]
    public async Task Action_WithSource_SendsToTheMatchingAppIgnoringCase()
    {
        // Arrange: suena Spotify, pero se pide Brave escrito en mayúsculas.
        _mediaController.EnqueueSessions(Spotify, Brave);

        // Act
        await InvokeAsync("next", """{ "source": "BRAVE" }""");

        // Assert: el comando va a Brave, con su identificador exacto.
        Assert.Equal([(MediaCommand.NextTrack, (string?)"Brave")], _mediaController.Commands);
    }

    [Fact]
    public async Task Action_WithSourceOfAnAppThatIsNotOpen_FailsWithoutSendingAnything()
    {
        // Arrange: solo hay Brave.
        _mediaController.EnqueueSessions(Brave);

        // Act
        var exception = await Assert.ThrowsAsync<IntegrationActionException>(
            () => InvokeAsync("next", """{ "source": "spotify" }"""));

        // Assert: error claro y ningún comando (ni teclas) enviado.
        Assert.Equal("No media session for 'spotify'.", exception.Message);
        Assert.Empty(_mediaController.Commands);
    }

    [Fact]
    public async Task Action_WhenTheAppRejectsTheCommand_Fails()
    {
        // Arrange
        _mediaController.EnqueueSessions(Spotify);
        _mediaController.AcceptsCommands = false;

        // Act + Assert
        await Assert.ThrowsAsync<IntegrationActionException>(
            () => InvokeAsync("playPause", """{ "source": "spotify" }"""));
    }

    [Theory]
    [InlineData("""{ "source": "" }""")]
    [InlineData("""{ "source": null }""")]
    [InlineData("""{ "otherArgument": 1 }""")]
    public async Task Action_WithEmptyOrMissingSource_UsesTheCurrentSession(string arguments)
    {
        await InvokeAsync("next", arguments);

        Assert.Equal([(MediaCommand.NextTrack, (string?)null)], _mediaController.Commands);
    }

    [Fact]
    public async Task Action_WithSourceThatIsNotAString_Fails()
    {
        await Assert.ThrowsAsync<IntegrationActionException>(
            () => InvokeAsync("next", """{ "source": 42 }"""));
    }

    // ── Bucle de estado ─────────────────────────────────────────────────────

    [Fact]
    public async Task RunAsync_PublishesOnlyWhenSomethingChanges()
    {
        // Arrange: lo mismo dos veces y luego otra canción.
        _mediaController.EnqueueSessions(Spotify, Brave);
        _mediaController.EnqueueSessions(Spotify, Brave);
        _mediaController.EnqueueSessions(SpotifyOtherSong, Brave);
        MediaIntegration integration = CreateIntegration();

        // Act: 2 lecturas distintas × 2 topics = 4 publicaciones.
        await RunUntilPublishedAsync(integration, expectedCount: 4);

        // Assert: la lectura repetida no se publicó en ningún topic.
        Assert.Equal(
            [Spotify.ToNowPlaying(), SpotifyOtherSong.ToNowPlaying()],
            _statePublisher.PublishedTo(MediaIntegration.NowPlayingTopic));
        Assert.Equal(2, _statePublisher.PublishedTo(MediaIntegration.SessionsTopic).Count());
    }

    [Fact]
    public async Task RunAsync_ObservesPlaybackSignalDuringPublish()
    {
        var change = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var noFurtherChanges = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        MediaSessionInfo paused = Spotify with { IsPlaying = false };
        _mediaController.EnqueueSessions(Spotify);
        _mediaController.EnqueueSessions(paused);
        _mediaController.ChangeSignal = change.Task;
        _statePublisher.OnPublishedTo(MediaIntegration.NowPlayingTopic, state =>
        {
            if (((NowPlaying)state).IsPlaying)
            {
                _mediaController.ChangeSignal = noFurtherChanges.Task;
                change.SetResult();
            }
        });

        await RunUntilPublishedAsync(CreateIntegration(), expectedCount: 4);

        Assert.Equal(
            [Spotify.ToNowPlaying(), paused.ToNowPlaying()],
            _statePublisher.PublishedTo(MediaIntegration.NowPlayingTopic));
    }

    [Fact]
    public async Task RunAsync_PublishesAllSessionsAndTheCurrentOneAsNowPlaying()
    {
        // Arrange: Brave aparece primero en la lista, pero la actual es Spotify.
        _mediaController.EnqueueSessions(Brave, Spotify);
        MediaIntegration integration = CreateIntegration();

        // Act
        await RunUntilPublishedAsync(integration, expectedCount: 2);

        // Assert
        Assert.Equal(Spotify.ToNowPlaying(), _statePublisher.PublishedTo(MediaIntegration.NowPlayingTopic).Single());
        var sessions = (MediaSessionsState)_statePublisher.PublishedTo(MediaIntegration.SessionsTopic).Single();
        Assert.Equal([Brave, Spotify], sessions.Sessions);
    }

    [Fact]
    public async Task RunAsync_WithoutSessions_PublishesNothingPlaying()
    {
        _mediaController.EnqueueSessions();
        MediaIntegration integration = CreateIntegration();

        await RunUntilPublishedAsync(integration, expectedCount: 2);

        Assert.Equal(NowPlaying.Nothing, _statePublisher.PublishedTo(MediaIntegration.NowPlayingTopic).Single());
        var sessions = (MediaSessionsState)_statePublisher.PublishedTo(MediaIntegration.SessionsTopic).Single();
        Assert.Empty(sessions.Sessions);
    }

    [Fact]
    public async Task RunAsync_KeepsRunningAfterAReadFailure()
    {
        // Arrange: la primera lectura falla, la segunda funciona.
        _mediaController.EnqueueFailure();
        _mediaController.EnqueueSessions(Spotify);
        MediaIntegration integration = CreateIntegration();

        // Act
        await RunUntilPublishedAsync(integration, expectedCount: 2);

        // Assert: el fallo no detuvo el bucle.
        Assert.Equal(Spotify.ToNowPlaying(), _statePublisher.PublishedTo(MediaIntegration.NowPlayingTopic).Single());
    }

    // ── Carátulas ───────────────────────────────────────────────────────────

    [Fact]
    public async Task RunAsync_PublishesTheArtworkIdOfEachSession()
    {
        // Arrange: Spotify tiene carátula; Brave no.
        _mediaController.EnqueueSessions(Spotify, Brave);
        _mediaController.Artwork[SpotifyId] = Image("portada-a");
        MediaIntegration integration = CreateIntegration();

        // Act
        await RunUntilPublishedAsync(integration, expectedCount: 2);

        // Assert
        var state = (MediaSessionsState)_statePublisher.PublishedTo(MediaIntegration.SessionsTopic).Single();
        Assert.Equal("portada-a", state.Sessions[0].ArtworkId);
        Assert.Null(state.Sessions[1].ArtworkId);
    }

    [Fact]
    public async Task RunAsync_ReadsTheArtworkOnlyAFewTimesPerSong()
    {
        // Arrange: la misma canción durante más sondeos que ReadsPerTrack; luego cambia (y con
        // ella la carátula). Cada sondeo tarda 1 s, así que este test dura unos 6 s.
        for (int poll = 0; poll <= ArtworkTracker.ReadsPerTrack; poll++)
        {
            _mediaController.EnqueueSessions(Spotify);
        }

        _mediaController.EnqueueSessions(SpotifyOtherSong);
        _mediaController.Artwork[SpotifyId] = Image("portada-a");
        _statePublisher.OnPublishedTo(MediaIntegration.SessionsTopic, state =>
        {
            // En cuanto se publica la canción B, su carátula pasa a ser otra.
            if (((MediaSessionsState)state).Sessions.Single().Title == SpotifyOtherSong.Title)
            {
                _mediaController.Artwork[SpotifyId] = Image("portada-b");
            }
        });
        MediaIntegration integration = CreateIntegration();

        // Act: canción A + canción B (sin carátula aún) + canción B con su carátula = 3 publicaciones.
        await RunUntilPublishedAsync(integration, expectedCount: 3, topic: MediaIntegration.SessionsTopic);

        // Assert: la canción A se leyó solo ReadsPerTrack veces, no en cada sondeo...
        Assert.Equal(ArtworkTracker.ReadsPerTrack + 2, _mediaController.ArtworkRequests.Count);

        // ...y la carátula nueva llegó aunque Windows la diera más tarde que el título.
        string[] artworkIds = [.. _statePublisher.PublishedTo(MediaIntegration.SessionsTopic)
            .Select(state => ((MediaSessionsState)state).Sessions.Single().ArtworkId ?? "(ninguna)")];
        Assert.Equal(["portada-a", "portada-a", "portada-b"], artworkIds);
    }

    private static MediaArtwork Image(string text) => new(System.Text.Encoding.UTF8.GetBytes(text), "image/png");

    // ── Utilidades ──────────────────────────────────────────────────────────

    private MediaIntegration CreateIntegration() =>
        new(_mediaController, _statePublisher, new FakeAssetStore(), NullLogger<MediaIntegration>.Instance);

    /// <summary>Ejecuta una acción como lo haría el núcleo, con argumentos JSON opcionales.</summary>
    private Task InvokeAsync(string actionName, string? arguments)
    {
        IntegrationAction action = CreateIntegration().Actions.Single(candidate => candidate.Name == actionName);
        JsonElement? parsedArguments = arguments is null ? null : JsonDocument.Parse(arguments).RootElement;
        return action.Handler(parsedArguments, CancellationToken.None);
    }

    /// <summary>
    /// Ejecuta el bucle de fondo y lo cancela al alcanzar N publicaciones. Si se indica
    /// <paramref name="topic"/>, solo cuentan las publicaciones de ese topic.
    /// </summary>
    private async Task RunUntilPublishedAsync(MediaIntegration integration, int expectedCount, string? topic = null)
    {
        // Límite de seguridad: si algo falla, el test termina en 15 s en vez de colgarse.
        using var cancellation = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        _statePublisher.OnPublished = count =>
        {
            int relevant = topic is null ? count : _statePublisher.PublishedTo(topic).Count();
            if (relevant >= expectedCount)
            {
                cancellation.Cancel();
            }
        };

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => integration.RunAsync(cancellation.Token));
    }
}
