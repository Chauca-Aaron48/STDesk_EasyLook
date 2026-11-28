using Microsoft.Extensions.Logging.Abstractions;
using STDesk.Integrations.Media.Ports;

namespace STDesk.Integrations.Media.Tests;

/// <summary>
/// Tests de la lógica de la integración de media, usando adaptadores falsos.
/// Patrón Arrange / Act / Assert: preparar, ejecutar, comprobar.
/// </summary>
public sealed class MediaIntegrationTests
{
    private static readonly NowPlaying SongA = new(true, "Song A", "Artist A", "Album", true, "Spotify");
    private static readonly NowPlaying SongB = new(true, "Song B", "Artist B", "Album", true, "Spotify");

    private readonly FakeMediaController _mediaController = new();
    private readonly RecordingStatePublisher _statePublisher = new();

    [Theory]
    [InlineData("playPause", nameof(IMediaController.TogglePlayPauseAsync))]
    [InlineData("next", nameof(IMediaController.NextTrackAsync))]
    [InlineData("previous", nameof(IMediaController.PreviousTrackAsync))]
    public async Task Action_CallsMatchingControllerMethod(string actionName, string expectedCall)
    {
        // Arrange
        MediaIntegration integration = CreateIntegration();
        var action = integration.Actions.Single(candidate => candidate.Name == actionName);

        // Act
        await action.Handler(null, CancellationToken.None);

        // Assert
        Assert.Equal([expectedCall], _mediaController.Calls);
    }

    [Fact]
    public async Task RunAsync_PublishesOnlyWhenNowPlayingChanges()
    {
        // Arrange: la misma canción dos veces y luego otra distinta.
        _mediaController.EnqueueNowPlaying(SongA);
        _mediaController.EnqueueNowPlaying(SongA);
        _mediaController.EnqueueNowPlaying(SongB);
        MediaIntegration integration = CreateIntegration();

        // Act: se detiene el bucle en cuanto haya 2 publicaciones.
        await RunUntilPublishedAsync(integration, expectedCount: 2);

        // Assert: la repetición de SongA no se publicó.
        Assert.Equal([SongA, SongB], _statePublisher.Published.Select(entry => entry.Data));
        Assert.All(_statePublisher.Published, entry => Assert.Equal(MediaIntegration.NowPlayingTopic, entry.Topic));
    }

    [Fact]
    public async Task RunAsync_KeepsRunningAfterAReadFailure()
    {
        // Arrange: la primera lectura falla, la segunda funciona.
        _mediaController.EnqueueFailure();
        _mediaController.EnqueueNowPlaying(SongA);
        MediaIntegration integration = CreateIntegration();

        // Act
        await RunUntilPublishedAsync(integration, expectedCount: 1);

        // Assert: el fallo no detuvo el bucle.
        Assert.Equal(SongA, _statePublisher.Published.Single().Data);
    }

    private MediaIntegration CreateIntegration() =>
        new(_mediaController, _statePublisher, NullLogger<MediaIntegration>.Instance);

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
