using System.Text.Json;
using Microsoft.Extensions.Logging;
using STDesk.Core.Integrations;
using STDesk.Core.State;
using STDesk.Integrations.Audio.Ports;

namespace STDesk.Integrations.Audio;

/// <summary>
/// Integración "audio": volumen general (con teclas) y volumen de cada app (el mezclador de
/// Windows), y publica el volumen de cada app.
/// </summary>
/// <remarks>
/// Usa dos puertos: <see cref="IVolumeController"/> para el volumen general (sin "source") y
/// <see cref="IAudioSessionController"/> para el de cada app (con "source").
/// </remarks>
public sealed class AudioIntegration : IIntegration, IDisposable
{
    public const string IntegrationId = "audio";

    /// <summary>Topic con el volumen de cada app.</summary>
    public const string SessionsTopic = IntegrationId + ".sessions";

    /// <summary>Argumento: filtro de app ("spotify", "brave"...).</summary>
    public const string SourceArgument = "source";

    /// <summary>Argumento de "setVolume": nivel de 0 a 100.</summary>
    public const string LevelArgument = "level";

    /// <summary>Cuánto suben o bajan volumeUp y volumeDown el volumen de una app.</summary>
    public const int VolumeStep = 5;

    private const int MinLevel = 0;
    private const int MaxLevel = 100;

    // Sondeo cada segundo, como en media: refleja también los cambios hechos desde el mezclador.
    private static readonly TimeSpan PollInterval = TimeSpan.FromSeconds(1);

    private readonly IVolumeController _systemVolume;
    private readonly IAudioSessionController _sessionController;
    private readonly IStatePublisher _statePublisher;
    private readonly ILogger<AudioIntegration> _logger;

    // El estado se publica desde dos sitios (el bucle y las acciones); el semáforo evita que
    // se crucen, como un std::mutex. SemaphoreSlim admite "await" y un mutex no.
    private readonly SemaphoreSlim _publishLock = new(1, 1);
    private IReadOnlyList<AudioSessionInfo>? _lastPublished;

    public AudioIntegration(
        IVolumeController systemVolume,
        IAudioSessionController sessionController,
        IStatePublisher statePublisher,
        ILogger<AudioIntegration> logger)
    {
        _systemVolume = systemVolume;
        _sessionController = sessionController;
        _statePublisher = statePublisher;
        _logger = logger;

        Actions =
        [
            new IntegrationAction("volumeUp", "Volume up",
                (arguments, cancellationToken) => ChangeVolumeAsync(+VolumeStep, arguments, cancellationToken)),
            new IntegrationAction("volumeDown", "Volume down",
                (arguments, cancellationToken) => ChangeVolumeAsync(-VolumeStep, arguments, cancellationToken)),
            new IntegrationAction("toggleMute", "Mute / unmute", ToggleMuteAsync),
            new IntegrationAction("setVolume", "Set the volume of an app", SetVolumeAsync),
        ];
    }

    public string Id => IntegrationId;

    public string DisplayName => "Audio";

    public IReadOnlyList<IntegrationAction> Actions { get; }

    /// <summary>El contenedor de dependencias llama a Dispose al cerrar el servidor.</summary>
    public void Dispose() => _publishLock.Dispose();

    /// <summary>Bucle de fondo: publica el volumen de cada app cuando cambia.</summary>
    public async Task RunAsync(CancellationToken cancellationToken)
    {
        using var timer = new PeriodicTimer(PollInterval);
        bool lastReadFailed = false;

        do
        {
            try
            {
                await PublishSessionsAsync(cancellationToken);
                lastReadFailed = false;
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                // Solo el primer fallo de una racha, para no repetir el error cada segundo.
                if (!lastReadFailed)
                {
                    _logger.AudioSessionReadFailed(exception);
                    lastReadFailed = true;
                }
            }
        }
        while (await timer.WaitForNextTickAsync(cancellationToken));
    }

    private async Task ChangeVolumeAsync(int delta, JsonElement? arguments, CancellationToken cancellationToken)
    {
        string? source = ReadSource(arguments);
        if (source is null)
        {
            // Volumen general, con teclas: Windows muestra su indicador como con un teclado.
            await (delta > 0
                ? _systemVolume.VolumeUpAsync(cancellationToken)
                : _systemVolume.VolumeDownAsync(cancellationToken));
            return;
        }

        AudioSessionInfo session = await FindSessionAsync(source, cancellationToken);
        int level = Math.Clamp(session.Level + delta, MinLevel, MaxLevel);
        EnsureApplied(await _sessionController.SetVolumeAsync(session.App, level, cancellationToken), source);
        await PublishAfterChangeAsync(cancellationToken);
    }

    private async Task ToggleMuteAsync(JsonElement? arguments, CancellationToken cancellationToken)
    {
        string? source = ReadSource(arguments);
        if (source is null)
        {
            await _systemVolume.ToggleMuteAsync(cancellationToken);
            return;
        }

        AudioSessionInfo session = await FindSessionAsync(source, cancellationToken);
        EnsureApplied(await _sessionController.SetMuteAsync(session.App, !session.IsMuted, cancellationToken), source);
        await PublishAfterChangeAsync(cancellationToken);
    }

    private async Task SetVolumeAsync(JsonElement? arguments, CancellationToken cancellationToken)
    {
        // A diferencia de las otras acciones, aquí "source" es obligatorio: fijar un nivel
        // exacto del volumen general no se puede hacer con teclas.
        string source = ReadSource(arguments)
            ?? throw new IntegrationActionException($"'{SourceArgument}' is required.");
        int level = ReadLevel(arguments);

        AudioSessionInfo session = await FindSessionAsync(source, cancellationToken);
        EnsureApplied(await _sessionController.SetVolumeAsync(session.App, level, cancellationToken), source);
        await PublishAfterChangeAsync(cancellationToken);
    }

    private async Task<AudioSessionInfo> FindSessionAsync(string source, CancellationToken cancellationToken)
    {
        IReadOnlyList<AudioSessionInfo> sessions = await _sessionController.GetSessionsAsync(cancellationToken);

        // IntegrationActionException: el núcleo envía este mensaje tal cual al teléfono.
        return AudioSourceFilter.FindSession(sessions, source)
            ?? throw new IntegrationActionException($"No audio session for '{source}'.");
    }

    /// <summary>false = la app se cerró entre la búsqueda y el cambio.</summary>
    private static void EnsureApplied(bool applied, string source)
    {
        if (!applied)
        {
            throw new IntegrationActionException($"No audio session for '{source}'.");
        }
    }

    /// <summary>
    /// Publica el nuevo volumen en cuanto se cambia, sin esperar al siguiente sondeo: así la
    /// barra del móvil no "salta" al valor anterior durante un segundo.
    /// </summary>
    private async Task PublishAfterChangeAsync(CancellationToken cancellationToken)
    {
        try
        {
            await PublishSessionsAsync(cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            // El cambio ya se hizo: si falla la lectura, el bucle lo publicará más tarde.
            _logger.AudioSessionReadFailed(exception);
        }
    }

    /// <summary>Lee las sesiones y las publica si han cambiado desde la última vez.</summary>
    private async Task PublishSessionsAsync(CancellationToken cancellationToken)
    {
        await _publishLock.WaitAsync(cancellationToken);
        try
        {
            IReadOnlyList<AudioSessionInfo> sessions = await _sessionController.GetSessionsAsync(cancellationToken);

            // SequenceEqual compara elemento a elemento (los records se comparan por valor).
            if (_lastPublished is null || !sessions.SequenceEqual(_lastPublished))
            {
                _lastPublished = sessions;
                _statePublisher.Publish(SessionsTopic, new AudioSessionsState(sessions));
            }
        }
        finally
        {
            _publishLock.Release();
        }
    }

    /// <summary>Lee "source". null si no viene o está vacío (= volumen general).</summary>
    private static string? ReadSource(JsonElement? arguments)
    {
        if (!TryGetArgument(arguments, SourceArgument, out JsonElement value))
        {
            return null;
        }

        if (value.ValueKind != JsonValueKind.String)
        {
            throw new IntegrationActionException($"'{SourceArgument}' must be a string.");
        }

        string? text = value.GetString();
        return string.IsNullOrWhiteSpace(text) ? null : text.Trim();
    }

    /// <summary>Lee "level": un entero de 0 a 100 (no se aceptan "50" ni 50.5).</summary>
    private static int ReadLevel(JsonElement? arguments)
    {
        if (TryGetArgument(arguments, LevelArgument, out JsonElement value) &&
            value.ValueKind == JsonValueKind.Number &&
            value.TryGetInt32(out int level) &&
            level is >= MinLevel and <= MaxLevel)
        {
            return level;
        }

        throw new IntegrationActionException($"'{LevelArgument}' must be an integer between {MinLevel} and {MaxLevel}.");
    }

    /// <summary>true si los argumentos son un objeto y traen ese campo con un valor no null.</summary>
    private static bool TryGetArgument(JsonElement? arguments, string name, out JsonElement value)
    {
        value = default;
        return arguments is { ValueKind: JsonValueKind.Object } argumentsObject &&
            argumentsObject.TryGetProperty(name, out value) &&
            value.ValueKind != JsonValueKind.Null;
    }
}
