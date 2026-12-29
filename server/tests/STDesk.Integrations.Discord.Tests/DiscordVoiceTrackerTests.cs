using System.Text.Json;

namespace STDesk.Integrations.Discord.Tests;

public class DiscordVoiceTrackerTests
{
    // Respuesta de GET_SELECTED_VOICE_CHANNEL tal como la envía Discord (recortada).
    private const string ChannelJson = """
        {
          "id": "c1",
          "name": "General",
          "voice_states": [
            {
              "nick": null,
              "mute": false,
              "volume": 100,
              "voice_state": { "mute": false, "deaf": false, "self_mute": false, "self_deaf": false, "suppress": false },
              "user": { "id": "u2", "username": "zoe", "global_name": "Zoe", "avatar": "hash2" }
            },
            {
              "nick": "Capi",
              "volume": 150,
              "voice_state": { "self_mute": true, "self_deaf": false },
              "user": { "id": "u3", "username": "bob", "global_name": "Bob" }
            },
            {
              "volume": 100,
              "voice_state": { "self_mute": false, "self_deaf": false },
              "user": { "id": "me", "username": "aaron", "global_name": null }
            }
          ]
        }
        """;

    private static JsonElement Json(string json) => JsonDocument.Parse(json).RootElement.Clone();

    private static DiscordVoiceTracker TrackerInChannel()
    {
        var tracker = new DiscordVoiceTracker { SelfUserId = "me" };
        tracker.ApplyChannel(Json(ChannelJson));
        return tracker;
    }

    [Fact]
    public void ApplyChannel_ListsMembers_SelfFirstThenByName()
    {
        DiscordVoiceState state = TrackerInChannel().Snapshot("icon");

        Assert.Equal(DiscordStatus.Connected, state.Status);
        Assert.Equal(new DiscordChannelState("c1", "General"), state.Channel);
        Assert.Equal("icon", state.AppIconId);
        Assert.Equal(["me", "u3", "u2"], state.Members.Select(member => member.Id));
        Assert.True(state.Members[0].IsSelf);
    }

    [Fact]
    public void ApplyVoiceSettings_ReadsTheMicrophoneVolume()
    {
        var tracker = new DiscordVoiceTracker();

        tracker.ApplyVoiceSettings(Json("""{ "mute": false, "input": { "device_id": "default", "volume": 72.4 } }"""));

        Assert.Equal(72, tracker.InputVolume);
        Assert.Equal(72, tracker.Snapshot(null).InputVolume);
    }

    [Theory]
    [InlineData("VOICE_CONNECTED", DiscordConnectionState.Connected, 45)]
    [InlineData("CONNECTED", DiscordConnectionState.Connected, 45)]
    [InlineData("ICE_CHECKING", DiscordConnectionState.Connecting, null)]
    [InlineData("NO_ROUTE", DiscordConnectionState.NoRoute, null)]
    [InlineData("VOICE_DISCONNECTED", DiscordConnectionState.Disconnected, null)]
    public void ApplyConnectionStatus_MapsTheStateAndKeepsThePingOnlyWhileConnected(
        string discordState, string expectedState, int? expectedPing)
    {
        DiscordVoiceTracker tracker = TrackerInChannel();

        tracker.ApplyConnectionStatus(Json($$"""{ "state": "{{discordState}}", "last_ping": 44.6, "average_ping": 50 }"""));

        DiscordVoiceState state = tracker.Snapshot(null);
        Assert.Equal(expectedState, state.ConnectionState);
        Assert.Equal(expectedPing, state.Ping);
    }

    [Fact]
    public void ApplyConnectionStatus_WithoutChannel_ShowsNoConnection()
    {
        DiscordVoiceTracker tracker = TrackerInChannel();
        tracker.ApplyConnectionStatus(Json("""{ "state": "VOICE_CONNECTED", "last_ping": 40 }"""));

        tracker.ClearChannel();

        DiscordVoiceState state = tracker.Snapshot(null);
        Assert.Null(state.ConnectionState);
        Assert.Null(state.Ping);
    }

    [Fact]
    public void Avatars_OnlyMembersWithAProfilePicture()
    {
        Assert.Equal([("u2", "hash2")], TrackerInChannel().Avatars);
    }

    [Fact]
    public void Snapshot_UsesTheDownloadedAvatarIds()
    {
        DiscordVoiceState state = TrackerInChannel().Snapshot(null, new Dictionary<string, string> { ["hash2"] = "asset2" });

        Assert.Equal("asset2", state.Members.Single(member => member.Id == "u2").AvatarId);
        Assert.Null(state.Members.Single(member => member.Id == "me").AvatarId);
    }

    [Fact]
    public void ApplyChannel_NamePrefersNickThenGlobalNameThenUsername()
    {
        DiscordVoiceState state = TrackerInChannel().Snapshot(null);

        Assert.Equal(["aaron", "Capi", "Zoe"], state.Members.Select(member => member.Name));
    }

    [Fact]
    public void ApplyChannel_ReadsVolumeAndMute()
    {
        DiscordMemberState capi = TrackerInChannel().Snapshot(null).Members.Single(member => member.Id == "u3");

        Assert.Equal(150, capi.Volume);
        Assert.True(capi.IsMuted);
        Assert.False(capi.IsDeafened);
    }

    [Fact]
    public void ApplyChannel_Null_LeavesNoChannel()
    {
        DiscordVoiceTracker tracker = TrackerInChannel();

        tracker.ApplyChannel(Json("null"));

        Assert.Null(tracker.ChannelId);
        DiscordVoiceState state = tracker.Snapshot(null);
        Assert.Null(state.Channel);
        Assert.Empty(state.Members);
    }

    [Fact]
    public void SetSpeaking_MarksAndUnmarksTheMember()
    {
        DiscordVoiceTracker tracker = TrackerInChannel();

        tracker.SetSpeaking(Json("""{ "channel_id": "c1", "user_id": "u2" }"""), isSpeaking: true);
        Assert.True(tracker.Snapshot(null).Members.Single(member => member.Id == "u2").IsSpeaking);

        tracker.SetSpeaking(Json("""{ "channel_id": "c1", "user_id": "u2" }"""), isSpeaking: false);
        Assert.False(tracker.Snapshot(null).Members.Single(member => member.Id == "u2").IsSpeaking);
    }

    [Fact]
    public void ApplyVoiceState_AddsNewMemberAndKeepsVolumeWhenMissing()
    {
        DiscordVoiceTracker tracker = TrackerInChannel();

        tracker.ApplyVoiceState(Json("""
            { "voice_state": { "self_deaf": true }, "user": { "id": "u4", "username": "ana" } }
            """));
        tracker.SetUserVolume("u4", 80);
        tracker.ApplyVoiceState(Json("""
            { "voice_state": { "self_deaf": false }, "user": { "id": "u4", "username": "ana" } }
            """));

        DiscordMemberState ana = tracker.Snapshot(null).Members.Single(member => member.Id == "u4");
        Assert.Equal(80, ana.Volume);
        Assert.False(ana.IsDeafened);
    }

    [Fact]
    public void RemoveVoiceState_RemovesTheMember()
    {
        DiscordVoiceTracker tracker = TrackerInChannel();
        tracker.SetSpeaking(Json("""{ "user_id": "u2" }"""), isSpeaking: true);

        tracker.RemoveVoiceState(Json("""{ "user": { "id": "u2" } }"""));

        Assert.DoesNotContain(tracker.Snapshot(null).Members, member => member.Id == "u2");
    }

    [Fact]
    public void ApplyVoiceSettings_SelfMuteAndDeafComeFromSettings()
    {
        DiscordVoiceTracker tracker = TrackerInChannel();

        tracker.ApplyVoiceSettings(Json("""{ "mute": false, "deaf": true, "input": {} }"""));

        DiscordVoiceState state = tracker.Snapshot(null);
        Assert.False(state.IsMuted);
        Assert.True(state.IsDeafened);
        // Ensordecido implica no poder hablar.
        Assert.True(state.Members[0].IsMuted);
        Assert.True(state.Members[0].IsDeafened);
    }

    [Fact]
    public void ApplyVoiceSettings_MissingFields_KeepPreviousValues()
    {
        var tracker = new DiscordVoiceTracker();
        tracker.ApplyVoiceSettings(Json("""{ "mute": true, "deaf": false }"""));

        tracker.ApplyVoiceSettings(Json("""{ "deaf": true }"""));

        Assert.True(tracker.IsMuted);
        Assert.True(tracker.IsDeafened);
    }

    [Fact]
    public void SetUserVolume_UnknownUser_IsIgnored()
    {
        DiscordVoiceTracker tracker = TrackerInChannel();

        tracker.SetUserVolume("nobody", 50);

        Assert.Equal(3, tracker.Snapshot(null).Members.Count);
    }
}
