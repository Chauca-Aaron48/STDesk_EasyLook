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

    // ── Utilidades ──────────────────────────────────────────────────────────

    private MediaIntegration CreateIntegration() =>
        new(_mediaController, _statePublisher, NullLogger<MediaIntegration>.Instance);

    /// <summary>Ejecuta una acción como lo haría el núcleo, con argumentos JSON opcionales.</summary>
    private Task InvokeAsync(string actionName, string? arguments)
    {
        IntegrationAction action = CreateIntegration().Actions.Single(candidate => candidate.Name == actionName);
        JsonElement? parsedArguments = arguments is null ? null : JsonDocument.Parse(arguments).RootElement;
        return action.Handler(parsedArguments, CancellationToken.None);
    }

    /// <summary>Ejecuta el bucle de fondo y lo cancela al alcanzar N publicaciones.</summary>
    private async Task RunUntilPublishedAsync(MediaIntegration integration, int expectedCount)
    {
        // Límite de seguridad: si algo falla, el test termina en 10 s en vez de colgarse.
        using var cancellation = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        _statePublisher.OnPublished = count =>
        {
            if (count >= expectedCount)
            {
                cancellation.Cancel();
            }
        };

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => integration.RunAsync(cancellation.Token));
    }
}
