using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.Logging;
using STDesk.Core.Assets;
using STDesk.Core.Integrations;
using STDesk.Core.State;
using STDesk.Integrations.Discord.Ports;
using STDesk.Integrations.Discord.Rpc;

namespace STDesk.Integrations.Discord;

/// <summary>
/// Integración "discord": silenciar el micrófono, ensordecerse y ajustar el volumen de cada
/// persona de la llamada, y publica el estado de la voz en <c>discord.voice</c>.
/// </summary>
/// <remarks>
/// El volumen de la app Discord entera no va aquí: es su barra del mezclador de Windows, que ya
/// publica la integración de audio en <c>audio.sessions</c>.
/// </remarks>
public sealed class DiscordIntegration : IIntegration, IDisposable
{
    public const string IntegrationId = "discord";

    /// <summary>Topic con el estado de la voz.</summary>
    public const string VoiceTopic = IntegrationId + ".voice";

    /// <summary>Argumentos de <c>discord.setUserVolume</c>.</summary>
    public const string UserIdArgument = "userId";

    public const string VolumeArgument = "volume";

    public const int MinUserVolume = 0;
    public const int MaxUserVolume = 200;

    /// <summary>Límites de <c>discord.setInputVolume</c> (volumen de tu micrófono, como en Discord).</summary>
    public const int MinInputVolume = 0;
    public const int MaxInputVolume = 100;

    /// <summary>Nombre del proceso de Discord, para su icono.</summary>
    private const string DiscordProcess = "Discord";

    private static readonly string[] Scopes = ["rpc", "rpc.voice.read", "rpc.voice.write"];

    /// <summary>Si Discord está cerrado, cada cuánto se vuelve a mirar.</summary>
    private static readonly TimeSpan ReconnectDelay = TimeSpan.FromSeconds(5);

    /// <summary>
    /// Tras rechazar la autorización no se vuelve a preguntar sola enseguida (la ventana de
    /// Discord saldría una y otra vez): se espera esto o a que el teléfono pida reintentar.
    /// </summary>
    private static readonly TimeSpan AuthorizationRetryDelay = TimeSpan.FromMinutes(30);

    /// <summary>Tiempo para aceptar la ventana de autorización en Discord.</summary>
    private static readonly TimeSpan AuthorizationTimeout = TimeSpan.FromMinutes(5);

    private static readonly string[] ChannelEvents =
        ["VOICE_STATE_CREATE", "VOICE_STATE_UPDATE", "VOICE_STATE_DELETE", "SPEAKING_START", "SPEAKING_STOP"];

    private readonly DiscordOptions _options;
    private readonly IDiscordIpc _ipc;
    private readonly IDiscordOAuth _oauth;
    private readonly IDiscordTokenStore _tokenStore;
    private readonly IAppIconReader _iconReader;
    private readonly IDiscordAvatarDownloader _avatarDownloader;
    private readonly IAssetStore _assetStore;
    private readonly IStatePublisher _statePublisher;
    private readonly ILogger<DiscordIntegration> _logger;
    private readonly TimeProvider _timeProvider;

    // El estado se toca desde el bucle de eventos y desde las acciones: un candado los ordena.
    private readonly Lock _gate = new();
    private DiscordVoiceTracker? _tracker;
    private DiscordRpcClient? _client;
    private string? _appIconId;
    private string? _status;

    // Fotos de perfil, por su campo "avatar": id en /assets, o null si la descarga falló (no se
    // reintenta hasta reiniciar el servidor). Las que se están descargando van en _avatarsLoading.
    private readonly Dictionary<string, string?> _avatarIds = [];
    private readonly HashSet<string> _avatarsLoading = [];
    private CancellationToken _runToken;

    // El teléfono pide reintentar la autorización: se "suelta" este semáforo.
    private readonly SemaphoreSlim _retrySignal = new(0, 1);

    public DiscordIntegration(
        DiscordOptions options,
        IDiscordIpc ipc,
        IDiscordOAuth oauth,
        IDiscordTokenStore tokenStore,
        IAppIconReader iconReader,
        IDiscordAvatarDownloader avatarDownloader,
        IAssetStore assetStore,
        IStatePublisher statePublisher,
        ILogger<DiscordIntegration> logger,
        TimeProvider? timeProvider = null)
    {
        _options = options;
        _ipc = ipc;
        _oauth = oauth;
        _tokenStore = tokenStore;
        _iconReader = iconReader;
        _avatarDownloader = avatarDownloader;
        _assetStore = assetStore;
        _statePublisher = statePublisher;
        _logger = logger;
        _timeProvider = timeProvider ?? TimeProvider.System;

        Actions =
        [
            new IntegrationAction("toggleMute", "Mute / unmute your microphone",
                (_, cancellationToken) => ToggleVoiceSettingAsync("mute", tracker => tracker.IsMuted, cancellationToken)),
            new IntegrationAction("toggleDeaf", "Deafen / undeafen",
                (_, cancellationToken) => ToggleVoiceSettingAsync("deaf", tracker => tracker.IsDeafened, cancellationToken)),
            new IntegrationAction("setUserVolume", "Set the volume of a person in the call", SetUserVolumeAsync),
            new IntegrationAction("setInputVolume", "Set the volume of your microphone", SetInputVolumeAsync),
            new IntegrationAction("leaveChannel", "Leave the voice channel", (_, cancellationToken) => LeaveChannelAsync(cancellationToken)),
            IntegrationAction.Create("retry", "Ask for the Discord authorization again", _ =>
            {
                // Si ya había un reintento pendiente, no hace falta otro.
                if (_retrySignal.CurrentCount == 0)
                {
                    _retrySignal.Release();
                }

                return Task.CompletedTask;
            }),
        ];
    }

    public string Id => IntegrationId;

    public string DisplayName => "Discord";

    public IReadOnlyList<IntegrationAction> Actions { get; }

    public void Dispose() => _retrySignal.Dispose();

    public async Task RunAsync(CancellationToken cancellationToken)
    {
        _runToken = cancellationToken;
        if (!_options.IsConfigured)
        {
            PublishStatus(DiscordStatus.NotConfigured);
            _logger.NotConfigured();
            await Task.Delay(Timeout.Infinite, cancellationToken);
        }

        while (true)
        {
            TimeSpan retryDelay = ReconnectDelay;
            IDiscordIpcConnection? connection = await _ipc.ConnectAsync(cancellationToken);
            if (connection is null)
            {
                PublishStatus(DiscordStatus.DiscordClosed);
            }
            else
            {
                try
                {
                    retryDelay = await RunSessionAsync(connection, cancellationToken);
                }
                catch (Exception exception) when (exception is IOException or DiscordRpcException or TimeoutException or JsonException)
                {
                    _logger.ConnectionLost(exception);
                }
                finally
                {
                    lock (_gate)
                    {
                        _client = null;
                        _tracker = null;
                    }

                    if (_status == DiscordStatus.Connected)
                    {
                        _logger.Disconnected();
                    }

                    if (_status != DiscordStatus.AuthorizationFailed)
                    {
                        PublishStatus(DiscordStatus.DiscordClosed);
                    }
                }
            }

            // Espera normal, o la petición del teléfono de reintentar la autorización.
            await _retrySignal.WaitAsync(retryDelay, cancellationToken);
        }
    }

    /// <summary>
    /// Una conexión con Discord, de principio a fin. Devuelve cuánto esperar antes de la siguiente.
    /// </summary>
    private async Task<TimeSpan> RunSessionAsync(IDiscordIpcConnection connection, CancellationToken cancellationToken)
    {
        await using var client = new DiscordRpcClient(connection);
        JsonElement user = await client.HandshakeAsync(_options.ClientId, cancellationToken)
            .WaitAsync(DiscordRpcClient.DefaultTimeout, cancellationToken);

        if (!await AuthenticateAsync(client, cancellationToken))
        {
            return AuthorizationRetryDelay;
        }

        _appIconId ??= await ReadAppIconAsync(cancellationToken);

        var tracker = new DiscordVoiceTracker { SelfUserId = ReadString(user, "id") };
        lock (_gate)
        {
            _tracker = tracker;
            _client = client;
        }

        // Eventos generales: micrófono/auriculares y cambio de canal de voz.
        await client.SubscribeAsync("VOICE_SETTINGS_UPDATE", null, cancellationToken);
        await client.SubscribeAsync("VOICE_CHANNEL_SELECT", null, cancellationToken);
        // Estado de la conexión de voz y ping: Discord lo envía cada pocos segundos.
        await client.SubscribeAsync("VOICE_CONNECTION_STATUS", null, cancellationToken);

        JsonElement settings = await client.SendCommandAsync(
            "GET_VOICE_SETTINGS", null, cancellationToken, timeout: DiscordRpcClient.DefaultTimeout);
        lock (_gate)
        {
            tracker.ApplyVoiceSettings(settings);
        }

        JsonElement channel = await client.SendCommandAsync(
            "GET_SELECTED_VOICE_CHANNEL", null, cancellationToken, timeout: DiscordRpcClient.DefaultTimeout);
        await SwitchChannelAsync(client, tracker, channel, cancellationToken);

        PublishConnected();
        string userName = FirstNonEmpty(ReadString(user, "global_name"), ReadString(user, "username")) ?? "?";
        _logger.Connected(userName);

        await foreach (RpcEvent rpcEvent in client.Events.ReadAllAsync(cancellationToken))
        {
            await HandleEventAsync(client, tracker, rpcEvent, cancellationToken);
            PublishConnected();
        }

        return ReconnectDelay;
    }

    /// <summary>
    /// Usa el token guardado (renovándolo si caducó) o, si no hay, pide la autorización en
    /// Discord. false si no se pudo.
    /// </summary>
    private async Task<bool> AuthenticateAsync(DiscordRpcClient client, CancellationToken cancellationToken)
    {
        DiscordTokens? tokens = _tokenStore.Load();
        if (tokens is not null)
        {
            if (tokens.ExpiresAt <= _timeProvider.GetUtcNow().AddMinutes(1))
            {
                tokens = await TryRefreshAsync(tokens, cancellationToken);
            }

            if (tokens is not null && await TryAuthenticateAsync(client, tokens, cancellationToken))
            {
                return true;
            }

            // El token guardado ya no sirve (p. ej. se quitó la autorización en Discord).
            _tokenStore.Clear();
        }

        PublishStatus(DiscordStatus.WaitingAuthorization);
        _logger.WaitingAuthorization();

        string code;
        try
        {
            var args = new JsonObject
            {
                ["client_id"] = _options.ClientId,
                ["scopes"] = new JsonArray([.. Scopes.Select(scope => JsonValue.Create(scope))]),
            };
            JsonElement response = await client.SendCommandAsync("AUTHORIZE", args, cancellationToken, timeout: AuthorizationTimeout);
            code = ReadString(response, "code") ?? throw new DiscordRpcException(0, "Discord did not return an authorization code.");
        }
        catch (Exception exception) when (exception is DiscordRpcException or TimeoutException)
        {
            _logger.AuthorizationDeclined(exception.Message);
            PublishStatus(DiscordStatus.AuthorizationFailed);
            return false;
        }

        try
        {
            tokens = await _oauth.ExchangeCodeAsync(code, cancellationToken);
        }
        catch (DiscordOAuthException exception)
        {
            _logger.TokenRequestFailed(_options.RedirectUri, exception.Message);
            PublishStatus(DiscordStatus.AuthorizationFailed);
            return false;
        }

        _tokenStore.Save(tokens);
        await client.SendCommandAsync("AUTHENTICATE", new JsonObject { ["access_token"] = tokens.AccessToken },
            cancellationToken, timeout: DiscordRpcClient.DefaultTimeout);
        return true;
    }

    private async Task<DiscordTokens?> TryRefreshAsync(DiscordTokens tokens, CancellationToken cancellationToken)
    {
        try
        {
            DiscordTokens refreshed = await _oauth.RefreshAsync(tokens.RefreshToken, cancellationToken);
            _tokenStore.Save(refreshed);
            return refreshed;
        }
        catch (DiscordOAuthException)
        {
            return null;
        }
    }

    private static async Task<bool> TryAuthenticateAsync(DiscordRpcClient client, DiscordTokens tokens, CancellationToken cancellationToken)
    {
        try
        {
            await client.SendCommandAsync("AUTHENTICATE", new JsonObject { ["access_token"] = tokens.AccessToken },
                cancellationToken, timeout: DiscordRpcClient.DefaultTimeout);
            return true;
        }
        catch (DiscordRpcException)
        {
            return false;
        }
    }

    private async Task HandleEventAsync(
        DiscordRpcClient client,
        DiscordVoiceTracker tracker,
        RpcEvent rpcEvent,
        CancellationToken cancellationToken)
    {
        switch (rpcEvent.Name)
        {
            case "VOICE_CHANNEL_SELECT":
                // Solo trae el id: se piden los datos del canal nuevo (o se vacía si saliste).
                JsonElement channel = ReadString(rpcEvent.Data, "channel_id") is { } channelId
                    ? await client.SendCommandAsync("GET_CHANNEL", new JsonObject { ["channel_id"] = channelId },
                        cancellationToken, timeout: DiscordRpcClient.DefaultTimeout)
                    : default;
                await SwitchChannelAsync(client, tracker, channel, cancellationToken);
                return;
        }

        lock (_gate)
        {
            switch (rpcEvent.Name)
            {
                case "VOICE_SETTINGS_UPDATE":
                    tracker.ApplyVoiceSettings(rpcEvent.Data);
                    break;
                case "VOICE_CONNECTION_STATUS":
                    tracker.ApplyConnectionStatus(rpcEvent.Data);
                    break;
                case "VOICE_STATE_CREATE":
                case "VOICE_STATE_UPDATE":
                    tracker.ApplyVoiceState(rpcEvent.Data);
                    break;
                case "VOICE_STATE_DELETE":
                    tracker.RemoveVoiceState(rpcEvent.Data);
                    break;
                case "SPEAKING_START":
                    tracker.SetSpeaking(rpcEvent.Data, isSpeaking: true);
                    break;
                case "SPEAKING_STOP":
                    tracker.SetSpeaking(rpcEvent.Data, isSpeaking: false);
                    break;
            }
        }
    }

    /// <summary>
    /// Cambia de canal: deja de escuchar los eventos del anterior y empieza con los del nuevo.
    /// <paramref name="channel"/> vacío = ya no estás en ningún canal.
    /// </summary>
    private async Task SwitchChannelAsync(
        DiscordRpcClient client,
        DiscordVoiceTracker tracker,
        JsonElement channel,
        CancellationToken cancellationToken)
    {
        string? previousId = tracker.ChannelId;
        if (previousId is not null)
        {
            foreach (string eventName in ChannelEvents)
            {
                try
                {
                    await client.UnsubscribeAsync(eventName, ChannelArgs(previousId), cancellationToken);
                }
                catch (DiscordRpcException)
                {
                    // Discord ya lo había olvidado: no importa.
                }
            }
        }

        string? newId;
        lock (_gate)
        {
            tracker.ApplyChannel(channel);
            newId = tracker.ChannelId;
        }

        if (newId is null)
        {
            if (previousId is not null)
            {
                _logger.LeftChannel();
            }

            return;
        }

        foreach (string eventName in ChannelEvents)
        {
            await client.SubscribeAsync(eventName, ChannelArgs(newId), cancellationToken);
        }

        string channelName = ReadString(channel, "name") ?? newId;
        _logger.JoinedChannel(channelName);
    }

    private async Task ToggleVoiceSettingAsync(
        string setting,
        Func<DiscordVoiceTracker, bool> currentValue,
        CancellationToken cancellationToken)
    {
        (DiscordRpcClient client, DiscordVoiceTracker tracker) = RequireConnection();
        bool target;
        lock (_gate)
        {
            target = !currentValue(tracker);
        }

        JsonElement response = await client.SendCommandAsync(
            "SET_VOICE_SETTINGS", new JsonObject { [setting] = target }, cancellationToken, timeout: DiscordRpcClient.DefaultTimeout);
        lock (_gate)
        {
            tracker.ApplyVoiceSettings(response);
        }

        PublishConnected();
    }

    private async Task SetUserVolumeAsync(JsonElement? arguments, CancellationToken cancellationToken)
    {
        if (arguments is not { ValueKind: JsonValueKind.Object } args ||
            ReadString(args, UserIdArgument) is not { Length: > 0 } userId)
        {
            throw new IntegrationActionException($"'{UserIdArgument}' is required.");
        }

        if (!args.TryGetProperty(VolumeArgument, out JsonElement volumeValue) ||
            volumeValue.ValueKind != JsonValueKind.Number ||
            !volumeValue.TryGetInt32(out int volume) ||
            volume is < MinUserVolume or > MaxUserVolume)
        {
            throw new IntegrationActionException(
                $"'{VolumeArgument}' must be an integer between {MinUserVolume} and {MaxUserVolume}.");
        }

        (DiscordRpcClient client, DiscordVoiceTracker tracker) = RequireConnection();
        await client.SendCommandAsync(
            "SET_USER_VOICE_SETTINGS",
            new JsonObject { ["user_id"] = userId, ["volume"] = volume },
            cancellationToken,
            timeout: DiscordRpcClient.DefaultTimeout);

        lock (_gate)
        {
            tracker.SetUserVolume(userId, volume);
        }

        PublishConnected();
    }

    private async Task SetInputVolumeAsync(JsonElement? arguments, CancellationToken cancellationToken)
    {
        if (arguments is not { ValueKind: JsonValueKind.Object } args ||
            !args.TryGetProperty(VolumeArgument, out JsonElement volumeValue) ||
            volumeValue.ValueKind != JsonValueKind.Number ||
            !volumeValue.TryGetInt32(out int volume) ||
            volume is < MinInputVolume or > MaxInputVolume)
        {
            throw new IntegrationActionException(
                $"'{VolumeArgument}' must be an integer between {MinInputVolume} and {MaxInputVolume}.");
        }

        (DiscordRpcClient client, DiscordVoiceTracker tracker) = RequireConnection();
        JsonElement response = await client.SendCommandAsync(
            "SET_VOICE_SETTINGS",
            new JsonObject { ["input"] = new JsonObject { ["volume"] = volume } },
            cancellationToken,
            timeout: DiscordRpcClient.DefaultTimeout);
        lock (_gate)
        {
            tracker.ApplyVoiceSettings(response);
        }

        PublishConnected();
    }

    /// <summary>
    /// Sale del canal de voz (como el botón de colgar de Discord; si compartías pantalla, también
    /// se corta). El estado nuevo llega después con el evento <c>VOICE_CHANNEL_SELECT</c>.
    /// </summary>
    private async Task LeaveChannelAsync(CancellationToken cancellationToken)
    {
        (DiscordRpcClient client, _) = RequireConnection();
        await client.SendCommandAsync(
            "SELECT_VOICE_CHANNEL",
            new JsonObject { ["channel_id"] = null },
            cancellationToken,
            timeout: DiscordRpcClient.DefaultTimeout);
    }

    private (DiscordRpcClient Client, DiscordVoiceTracker Tracker) RequireConnection()
    {
        lock (_gate)
        {
            return _client is not null && _tracker is not null
                ? (_client, _tracker)
                : throw new IntegrationActionException("Discord is not connected.");
        }
    }

    private async Task<string?> ReadAppIconAsync(CancellationToken cancellationToken)
    {
        IconImage? icon = await _iconReader.ReadAsync(DiscordProcess, cancellationToken);
        return icon is null ? null : _assetStore.Add(icon.Content, icon.ContentType);
    }

    private void PublishStatus(string status)
    {
        _status = status;
        _statePublisher.Publish(VoiceTopic, DiscordVoiceState.Disconnected(status, _appIconId));
    }

    private void PublishConnected()
    {
        DiscordVoiceState state;
        List<(string UserId, string AvatarHash)> missingAvatars;
        lock (_gate)
        {
            if (_tracker is null)
            {
                return;
            }

            Dictionary<string, string> avatarIds = _avatarIds
                .Where(pair => pair.Value is not null)
                .ToDictionary(pair => pair.Key, pair => pair.Value!);
            state = _tracker.Snapshot(_appIconId, avatarIds);

            missingAvatars = [.. _tracker.Avatars.Where(avatar =>
                !_avatarIds.ContainsKey(avatar.AvatarHash) && _avatarsLoading.Add(avatar.AvatarHash))];
        }

        _status = DiscordStatus.Connected;
        _statePublisher.Publish(VoiceTopic, state);

        foreach ((string userId, string avatarHash) in missingAvatars)
        {
            _ = LoadAvatarAsync(userId, avatarHash);
        }
    }

    /// <summary>
    /// Descarga una foto de perfil sin frenar los eventos de Discord y, cuando llega, vuelve a
    /// publicar el estado con ella. Cada foto se descarga una sola vez.
    /// </summary>
    private async Task LoadAvatarAsync(string userId, string avatarHash)
    {
        string? assetId = null;
        try
        {
            IconImage? image = await _avatarDownloader.DownloadAsync(userId, avatarHash, _runToken);
            if (image is not null)
            {
                assetId = _assetStore.Add(image.Content, image.ContentType);
            }
        }
        catch (OperationCanceledException)
        {
            // El servidor se está cerrando.
            return;
        }
        catch (Exception exception)
        {
            _logger.AvatarDownloadFailed(exception.Message);
        }
        finally
        {
            lock (_gate)
            {
                _avatarsLoading.Remove(avatarHash);
            }
        }

        lock (_gate)
        {
            _avatarIds[avatarHash] = assetId;
        }

        if (assetId is not null)
        {
            PublishConnected();
        }
    }

    private static JsonObject ChannelArgs(string channelId) => new() { ["channel_id"] = channelId };

    private static string? FirstNonEmpty(params string?[] values) =>
        values.FirstOrDefault(value => !string.IsNullOrWhiteSpace(value));

    private static string? ReadString(JsonElement element, string property) =>
        element.ValueKind == JsonValueKind.Object &&
        element.TryGetProperty(property, out JsonElement value) &&
        value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;
}
