using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.Logging.Abstractions;
using STDesk.Core.Integrations;
using STDesk.Integrations.Discord.Ports;

namespace STDesk.Integrations.Discord.Tests;

public sealed class DiscordIntegrationTests : IAsyncDisposable
{
    private static readonly DiscordOptions Configured = new() { ClientId = "123", ClientSecret = "secret" };

    private static readonly DateTimeOffset Now = new(2026, 12, 9, 12, 0, 0, TimeSpan.Zero);

    private static readonly DiscordTokens ValidTokens = new("stored-access", "stored-refresh", Now.AddDays(3));

    private readonly FakeDiscordIpc _ipc = new();
    private readonly FakeDiscordOAuth _oauth = new();
    private readonly FakeTokenStore _tokenStore = new();
    private readonly FakeAvatarDownloader _avatars = new();
    private readonly RecordingStatePublisher _publisher = new();
    private readonly CancellationTokenSource _stop = new();
    private DiscordIntegration? _integration;
    private Task? _run;

    public async ValueTask DisposeAsync()
    {
        await _stop.CancelAsync();
        if (_run is not null)
        {
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => _run);
        }

        _integration?.Dispose();
        _publisher.Dispose();
        _stop.Dispose();
    }

    [Fact]
    public async Task RunAsync_NotConfigured_PublishesNotConfigured()
    {
        Start(new DiscordOptions());

        await _publisher.WaitForStatusAsync(DiscordStatus.NotConfigured);

        Assert.Equal(0, _ipc.Attempts);
    }

    [Fact]
    public async Task RunAsync_DiscordClosed_PublishesDiscordClosed()
    {
        Start();

        await _publisher.WaitForStatusAsync(DiscordStatus.DiscordClosed);
    }

    [Fact]
    public async Task RunAsync_StoredToken_AuthenticatesWithoutAskingAndPublishesTheCall()
    {
        _tokenStore.Tokens = ValidTokens;
        FakeDiscordConnection discord = DiscordInCall();
        Start();

        DiscordVoiceState state = await _publisher.WaitForStatusAsync(DiscordStatus.Connected);

        Assert.Empty(discord.SentCommands("AUTHORIZE"));
        Assert.Equal("stored-access", (string?)Assert.Single(discord.SentCommands("AUTHENTICATE"))["args"]!["access_token"]);
        Assert.Equal(new DiscordChannelState("c1", "General"), state.Channel);
        Assert.Equal(["me", "u2"], state.Members.Select(member => member.Id));
        Assert.Equal("icon-Discord", state.AppIconId);

        // Escucha los eventos del canal en el que está.
        Assert.Contains(discord.SentCommands("SUBSCRIBE"),
            message => (string?)message["evt"] == "SPEAKING_START" && (string?)message["args"]!["channel_id"] == "c1");
    }

    [Fact]
    public async Task RunAsync_NoToken_AuthorizesExchangesTheCodeAndSavesTheToken()
    {
        FakeDiscordConnection discord = DiscordInCall();
        discord.Responses["AUTHORIZE"] = _ => new JsonObject { ["code"] = "the-code" };
        Start();

        await _publisher.WaitForStatusAsync(DiscordStatus.Connected);

        Assert.Equal(DiscordStatus.WaitingAuthorization, _publisher.Published[0].Status);
        JsonObject authorize = Assert.Single(discord.SentCommands("AUTHORIZE"));
        Assert.Equal("123", (string?)authorize["args"]!["client_id"]);
        Assert.Equal(["the-code"], _oauth.ExchangedCodes);
        Assert.Equal(FakeDiscordOAuth.ExchangedTokens, _tokenStore.Tokens);
        Assert.Equal("new-access", (string?)Assert.Single(discord.SentCommands("AUTHENTICATE"))["args"]!["access_token"]);
    }

    [Fact]
    public async Task RunAsync_ExpiredToken_IsRefreshedFirst()
    {
        _tokenStore.Tokens = ValidTokens with { ExpiresAt = Now.AddSeconds(30) };
        FakeDiscordConnection discord = DiscordInCall();
        Start();

        await _publisher.WaitForStatusAsync(DiscordStatus.Connected);

        Assert.Equal(["stored-refresh"], _oauth.RefreshedTokensUsed);
        Assert.Equal(FakeDiscordOAuth.RefreshedTokens, _tokenStore.Tokens);
        Assert.Equal("refreshed-access", (string?)Assert.Single(discord.SentCommands("AUTHENTICATE"))["args"]!["access_token"]);
    }

    [Fact]
    public async Task RunAsync_AuthorizationDeclined_PublishesFailedAndRetryAsksAgain()
    {
        FakeDiscordConnection declined = DiscordInCall();
        declined.Errors["AUTHORIZE"] = (5000, "OAuth2 Error: access_denied");
        Start();

        await _publisher.WaitForStatusAsync(DiscordStatus.AuthorizationFailed);
        Assert.Null(_tokenStore.Tokens);

        // El teléfono pide reintentar: vuelve a conectar sin esperar los 30 minutos.
        FakeDiscordConnection accepted = DiscordInCall();
        accepted.Responses["AUTHORIZE"] = _ => new JsonObject { ["code"] = "the-code" };
        await InvokeAsync("retry");

        await _publisher.WaitForStatusAsync(DiscordStatus.Connected);
        Assert.Single(accepted.SentCommands("AUTHORIZE"));
    }

    [Fact]
    public async Task RunAsync_TokenExchangeFails_PublishesAuthorizationFailed()
    {
        _oauth.Fail = true;
        FakeDiscordConnection discord = DiscordInCall();
        discord.Responses["AUTHORIZE"] = _ => new JsonObject { ["code"] = "the-code" };
        Start();

        await _publisher.WaitForStatusAsync(DiscordStatus.AuthorizationFailed);

        Assert.Empty(discord.SentCommands("AUTHENTICATE"));
    }

    [Fact]
    public async Task RunAsync_DiscordCloses_PublishesDiscordClosed()
    {
        _tokenStore.Tokens = ValidTokens;
        FakeDiscordConnection discord = DiscordInCall();
        Start();
        await _publisher.WaitForStatusAsync(DiscordStatus.Connected);

        discord.Close();

        await _publisher.WaitForAsync(state =>
            state.Status == DiscordStatus.DiscordClosed && _publisher.Published.Any(s => s.Status == DiscordStatus.Connected));
        await Assert.ThrowsAsync<IntegrationActionException>(() => InvokeAsync("toggleMute"));
    }

    [Fact]
    public async Task SpeakingEvent_MarksTheMember()
    {
        _tokenStore.Tokens = ValidTokens;
        FakeDiscordConnection discord = DiscordInCall();
        Start();
        await _publisher.WaitForStatusAsync(DiscordStatus.Connected);

        discord.PushEvent("SPEAKING_START", new JsonObject { ["channel_id"] = "c1", ["user_id"] = "u2" });

        await _publisher.WaitForAsync(state => state.Members.Any(member => member.Id == "u2" && member.IsSpeaking));
    }

    [Fact]
    public async Task VoiceChannelSelect_SwitchesToTheNewChannel()
    {
        _tokenStore.Tokens = ValidTokens;
        FakeDiscordConnection discord = DiscordInCall();
        discord.Responses["GET_CHANNEL"] = _ => new JsonObject
        {
            ["id"] = "c2",
            ["name"] = "Juegos",
            ["voice_states"] = new JsonArray(),
        };
        Start();
        await _publisher.WaitForStatusAsync(DiscordStatus.Connected);

        discord.PushEvent("VOICE_CHANNEL_SELECT", new JsonObject { ["channel_id"] = "c2" });

        await _publisher.WaitForAsync(state => state.Channel?.Id == "c2");
        Assert.Contains(discord.SentCommands("UNSUBSCRIBE"), message => (string?)message["args"]!["channel_id"] == "c1");
        Assert.Contains(discord.SentCommands("SUBSCRIBE"), message => (string?)message["args"]!["channel_id"] == "c2");
    }

    [Fact]
    public async Task VoiceChannelSelect_WithoutChannel_LeavesTheCall()
    {
        _tokenStore.Tokens = ValidTokens;
        FakeDiscordConnection discord = DiscordInCall();
        Start();
        await _publisher.WaitForStatusAsync(DiscordStatus.Connected);

        discord.PushEvent("VOICE_CHANNEL_SELECT", new JsonObject { ["channel_id"] = null });

        DiscordVoiceState state = await _publisher.WaitForAsync(state => state.Status == DiscordStatus.Connected && state.Channel is null);
        Assert.Empty(state.Members);
    }

    [Fact]
    public async Task ToggleMute_SendsTheOppositeValueAndPublishesIt()
    {
        _tokenStore.Tokens = ValidTokens;
        FakeDiscordConnection discord = DiscordInCall();
        // Discord responde con la configuración ya cambiada.
        discord.Responses["SET_VOICE_SETTINGS"] = message => message["args"]!.DeepClone();
        Start();
        await _publisher.WaitForStatusAsync(DiscordStatus.Connected);

        await InvokeAsync("toggleMute");

        JsonObject sent = Assert.Single(discord.SentCommands("SET_VOICE_SETTINGS"));
        Assert.True((bool)sent["args"]!["mute"]!);
        Assert.True(_publisher.Published[^1].IsMuted);
    }

    [Fact]
    public async Task ToggleDeaf_SendsTheOppositeValue()
    {
        _tokenStore.Tokens = ValidTokens;
        FakeDiscordConnection discord = DiscordInCall();
        discord.Responses["SET_VOICE_SETTINGS"] = message => message["args"]!.DeepClone();
        Start();
        await _publisher.WaitForStatusAsync(DiscordStatus.Connected);

        await InvokeAsync("toggleDeaf");

        Assert.True((bool)Assert.Single(discord.SentCommands("SET_VOICE_SETTINGS"))["args"]!["deaf"]!);
        Assert.True(_publisher.Published[^1].IsDeafened);
    }

    [Fact]
    public async Task SetUserVolume_SendsItAndPublishesTheNewVolume()
    {
        _tokenStore.Tokens = ValidTokens;
        FakeDiscordConnection discord = DiscordInCall();
        Start();
        await _publisher.WaitForStatusAsync(DiscordStatus.Connected);

        await InvokeAsync("setUserVolume", """{ "userId": "u2", "volume": 175 }""");

        JsonObject sent = Assert.Single(discord.SentCommands("SET_USER_VOICE_SETTINGS"));
        Assert.Equal("u2", (string?)sent["args"]!["user_id"]);
        Assert.Equal(175, (int)sent["args"]!["volume"]!);
        Assert.Equal(175, _publisher.Published[^1].Members.Single(member => member.Id == "u2").Volume);
    }

    [Fact]
    public async Task SetInputVolume_SendsItAndPublishesTheNewVolume()
    {
        _tokenStore.Tokens = ValidTokens;
        FakeDiscordConnection discord = DiscordInCall();
        discord.Responses["SET_VOICE_SETTINGS"] = message => message["args"]!.DeepClone();
        Start();
        await _publisher.WaitForStatusAsync(DiscordStatus.Connected);

        await InvokeAsync("setInputVolume", """{ "volume": 35 }""");

        JsonObject sent = Assert.Single(discord.SentCommands("SET_VOICE_SETTINGS"));
        Assert.Equal(35, (int)sent["args"]!["input"]!["volume"]!);
        Assert.Equal(35, _publisher.Published[^1].InputVolume);
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("""{ "volume": 101 }""")]
    [InlineData("""{ "volume": -1 }""")]
    [InlineData("""{ "volume": "alto" }""")]
    public async Task SetInputVolume_InvalidArguments_Throw(string arguments)
    {
        Start();

        await Assert.ThrowsAsync<IntegrationActionException>(() => InvokeAsync("setInputVolume", arguments));
    }

    [Fact]
    public async Task VoiceConnectionStatus_PublishesTheStateAndPing()
    {
        _tokenStore.Tokens = ValidTokens;
        FakeDiscordConnection discord = DiscordInCall();
        Start();
        await _publisher.WaitForStatusAsync(DiscordStatus.Connected);
        Assert.Contains(discord.SentCommands("SUBSCRIBE"), message => (string?)message["evt"] == "VOICE_CONNECTION_STATUS");

        discord.PushEvent("VOICE_CONNECTION_STATUS", new JsonObject { ["state"] = "VOICE_CONNECTED", ["last_ping"] = 38 });

        DiscordVoiceState state = await _publisher.WaitForAsync(state => state.Ping is not null);
        Assert.Equal(DiscordConnectionState.Connected, state.ConnectionState);
        Assert.Equal(38, state.Ping);
    }

    [Fact]
    public async Task LeaveChannel_AsksDiscordToSelectNoChannel()
    {
        _tokenStore.Tokens = ValidTokens;
        FakeDiscordConnection discord = DiscordInCall();
        Start();
        await _publisher.WaitForStatusAsync(DiscordStatus.Connected);

        await InvokeAsync("leaveChannel");

        JsonObject sent = Assert.Single(discord.SentCommands("SELECT_VOICE_CHANNEL"));
        JsonObject args = Assert.IsType<JsonObject>(sent["args"]);
        Assert.True(args.ContainsKey("channel_id"));
        Assert.Null(args["channel_id"]);
    }

    [Fact]
    public async Task Avatars_AreDownloadedOnceAndPublished()
    {
        _tokenStore.Tokens = ValidTokens;
        DiscordInCall();
        Start();

        // "me" no tiene foto; la de "u2" llega después, en otra publicación.
        DiscordVoiceState state = await _publisher.WaitForAsync(state =>
            state.Members.Any(member => member.Id == "u2" && member.AvatarId is not null));
        Assert.Equal("avatar-u2-hash2", state.Members.Single(member => member.Id == "u2").AvatarId);
        Assert.Null(state.Members.Single(member => member.Id == "me").AvatarId);
        Assert.Equal(1, _avatars.Downloads);
    }

    [Fact]
    public async Task Avatars_FailedDownload_KeepsTheInitialAndIsNotRetried()
    {
        _avatars.Fail = true;
        _tokenStore.Tokens = ValidTokens;
        FakeDiscordConnection discord = DiscordInCall();
        Start();
        await _publisher.WaitForStatusAsync(DiscordStatus.Connected);

        // Otro evento vuelve a publicar: no debe pedir la foto otra vez.
        discord.PushEvent("SPEAKING_START", new JsonObject { ["user_id"] = "u2" });
        DiscordVoiceState state = await _publisher.WaitForAsync(state => state.Members.Any(member => member.IsSpeaking));

        Assert.Null(state.Members.Single(member => member.Id == "u2").AvatarId);
        Assert.Equal(1, _avatars.Downloads);
    }

    [Theory]
    [InlineData("""{ "volume": 50 }""")]
    [InlineData("""{ "userId": "u2" }""")]
    [InlineData("""{ "userId": "u2", "volume": 201 }""")]
    [InlineData("""{ "userId": "u2", "volume": -1 }""")]
    [InlineData("""{ "userId": "u2", "volume": "alto" }""")]
    public async Task SetUserVolume_InvalidArguments_Throw(string arguments)
    {
        Start();

        await Assert.ThrowsAsync<IntegrationActionException>(() => InvokeAsync("setUserVolume", arguments));
    }

    [Fact]
    public async Task Actions_WhileDisconnected_Throw()
    {
        Start();
        await _publisher.WaitForStatusAsync(DiscordStatus.DiscordClosed);

        await Assert.ThrowsAsync<IntegrationActionException>(() => InvokeAsync("toggleMute"));
        await Assert.ThrowsAsync<IntegrationActionException>(() => InvokeAsync("leaveChannel"));
        await Assert.ThrowsAsync<IntegrationActionException>(
            () => InvokeAsync("setUserVolume", """{ "userId": "u2", "volume": 100 }"""));
    }

    /// <summary>Discord abierto con el usuario "me" en el canal "General" junto a "u2".</summary>
    private FakeDiscordConnection DiscordInCall()
    {
        var discord = new FakeDiscordConnection();
        discord.Responses["GET_VOICE_SETTINGS"] = _ => new JsonObject { ["mute"] = false, ["deaf"] = false };
        discord.Responses["GET_SELECTED_VOICE_CHANNEL"] = _ => new JsonObject
        {
            ["id"] = "c1",
            ["name"] = "General",
            ["voice_states"] = new JsonArray(
                new JsonObject { ["volume"] = 100, ["user"] = new JsonObject { ["id"] = "me", ["username"] = "aaron" } },
                new JsonObject { ["volume"] = 100, ["user"] = new JsonObject { ["id"] = "u2", ["username"] = "zoe", ["avatar"] = "hash2" } }),
        };
        _ipc.Enqueue(discord);
        return discord;
    }

    private void Start(DiscordOptions? options = null)
    {
        _integration = new DiscordIntegration(
            options ?? Configured,
            _ipc,
            _oauth,
            _tokenStore,
            new FakeIconReader(),
            _avatars,
            new FakeAssetStore(),
            _publisher,
            NullLogger<DiscordIntegration>.Instance,
            new FixedTimeProvider(Now));
        _run = Task.Run(() => _integration.RunAsync(_stop.Token));
    }

    private Task InvokeAsync(string action, string? arguments = null)
    {
        IntegrationAction found = _integration!.Actions.Single(candidate => candidate.Name == action);
        JsonElement? args = arguments is null ? null : JsonDocument.Parse(arguments).RootElement.Clone();
        return found.Handler(args, CancellationToken.None);
    }
}
