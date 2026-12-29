using System.Text.Json;

namespace STDesk.Integrations.Discord;

/// <summary>
/// Lleva la cuenta de lo que pasa en Discord (micrófono, canal, personas, quién habla) a partir
/// de sus respuestas y eventos, y lo convierte en <see cref="DiscordVoiceState"/>.
/// </summary>
/// <remarks>
/// Es lógica pura: recibe el JSON tal como lo envía Discord y no sabe nada de tuberías ni de
/// Windows, así que se prueba con mensajes de ejemplo.
/// </remarks>
internal sealed class DiscordVoiceTracker
{
    private readonly Dictionary<string, Member> _members = [];
    private readonly HashSet<string> _speaking = [];
    private DiscordChannelState? _channel;

    /// <summary>Id del usuario que tiene Discord abierto (viene en el saludo inicial).</summary>
    public string? SelfUserId { get; set; }

    public bool IsMuted { get; private set; }

    public bool IsDeafened { get; private set; }

    /// <summary>Volumen de tu micrófono (0-100); null hasta que Discord lo diga.</summary>
    public int? InputVolume { get; private set; }

    private string? _connectionState;
    private int? _ping;

    /// <summary>Canal de voz actual; null si no estás en ninguno.</summary>
    public string? ChannelId => _channel?.Id;

    /// <summary>Fotos de perfil de las personas del canal que tienen una: (id de usuario, campo <c>avatar</c>).</summary>
    public IEnumerable<(string UserId, string AvatarHash)> Avatars =>
        _members.Values.Where(member => member.AvatarHash is not null).Select(member => (member.Id, member.AvatarHash!));

    /// <summary>Respuesta de GET_VOICE_SETTINGS o evento VOICE_SETTINGS_UPDATE.</summary>
    public void ApplyVoiceSettings(JsonElement data)
    {
        if (data.ValueKind != JsonValueKind.Object)
        {
            return;
        }

        IsMuted = ReadBool(data, "mute") ?? IsMuted;
        IsDeafened = ReadBool(data, "deaf") ?? IsDeafened;
        if (data.TryGetProperty("input", out JsonElement input) && input.ValueKind == JsonValueKind.Object &&
            ReadNumber(input, "volume") is { } volume)
        {
            InputVolume = (int)Math.Clamp(Math.Round(volume), 0, 100);
        }
    }

    /// <summary>Evento VOICE_CONNECTION_STATUS: estado de la conexión de voz y su ping.</summary>
    public void ApplyConnectionStatus(JsonElement data)
    {
        if (data.ValueKind != JsonValueKind.Object)
        {
            return;
        }

        _connectionState = ReadString(data, "state") switch
        {
            "VOICE_CONNECTED" or "CONNECTED" => DiscordConnectionState.Connected,
            "NO_ROUTE" => DiscordConnectionState.NoRoute,
            "DISCONNECTED" or "VOICE_DISCONNECTED" => DiscordConnectionState.Disconnected,
            null => _connectionState,
            _ => DiscordConnectionState.Connecting,
        };

        double? ping = ReadNumber(data, "last_ping") ?? ReadNumber(data, "average_ping");
        _ping = _connectionState == DiscordConnectionState.Connected && ping is { } value ? (int)Math.Round(value) : null;
    }

    /// <summary>
    /// Respuesta de GET_SELECTED_VOICE_CHANNEL o GET_CHANNEL: el canal con todas sus personas.
    /// null (no estás en ningún canal) lo vacía.
    /// </summary>
    public void ApplyChannel(JsonElement data)
    {
        _members.Clear();
        _speaking.Clear();

        if (data.ValueKind != JsonValueKind.Object || ReadString(data, "id") is not { } id)
        {
            _channel = null;
            _connectionState = null;
            _ping = null;
            return;
        }

        _channel = new DiscordChannelState(id, ReadString(data, "name") ?? "");
        if (data.TryGetProperty("voice_states", out JsonElement voiceStates) && voiceStates.ValueKind == JsonValueKind.Array)
        {
            foreach (JsonElement voiceState in voiceStates.EnumerateArray())
            {
                ApplyVoiceState(voiceState);
            }
        }
    }

    /// <summary>Saliste del canal de voz.</summary>
    public void ClearChannel() => ApplyChannel(default);

    /// <summary>Evento VOICE_STATE_CREATE o VOICE_STATE_UPDATE: alguien entró o cambió algo.</summary>
    public void ApplyVoiceState(JsonElement data)
    {
        if (data.ValueKind != JsonValueKind.Object ||
            !data.TryGetProperty("user", out JsonElement user) ||
            ReadString(user, "id") is not { } userId)
        {
            return;
        }

        string name = FirstNonEmpty(
            ReadString(data, "nick"),
            ReadString(user, "global_name"),
            ReadString(user, "username")) ?? userId;

        bool isMuted = false;
        bool isDeafened = false;
        if (data.TryGetProperty("voice_state", out JsonElement voice) && voice.ValueKind == JsonValueKind.Object)
        {
            isMuted = ReadBool(voice, "self_mute") == true || ReadBool(voice, "mute") == true || ReadBool(voice, "suppress") == true;
            isDeafened = ReadBool(voice, "self_deaf") == true || ReadBool(voice, "deaf") == true;
        }

        int volume = data.TryGetProperty("volume", out JsonElement volumeValue) && volumeValue.TryGetDouble(out double level)
            ? (int)Math.Round(level)
            : _members.TryGetValue(userId, out Member? known) ? known.Volume : 100;

        _members[userId] = new Member(userId, name, volume, isMuted, isDeafened, ReadString(user, "avatar"));
    }

    /// <summary>Evento VOICE_STATE_DELETE: alguien salió del canal.</summary>
    public void RemoveVoiceState(JsonElement data)
    {
        if (data.ValueKind == JsonValueKind.Object &&
            data.TryGetProperty("user", out JsonElement user) &&
            ReadString(user, "id") is { } userId)
        {
            _members.Remove(userId);
            _speaking.Remove(userId);
        }
    }

    /// <summary>Eventos SPEAKING_START y SPEAKING_STOP.</summary>
    public void SetSpeaking(JsonElement data, bool isSpeaking)
    {
        if (data.ValueKind != JsonValueKind.Object || ReadString(data, "user_id") is not { } userId)
        {
            return;
        }

        if (isSpeaking)
        {
            _speaking.Add(userId);
        }
        else
        {
            _speaking.Remove(userId);
        }
    }

    /// <summary>Discord confirmó el nuevo volumen de una persona.</summary>
    public void SetUserVolume(string userId, int volume)
    {
        if (_members.TryGetValue(userId, out Member? member))
        {
            _members[userId] = member with { Volume = volume };
        }
    }

    /// <summary>Estado para publicar. Tú vas primero; el resto, por nombre.</summary>
    /// <param name="appIconId">Icono de Discord en <c>/assets</c>.</param>
    /// <param name="avatarIds">Fotos ya descargadas: campo <c>avatar</c> → id en <c>/assets</c>.</param>
    public DiscordVoiceState Snapshot(string? appIconId, IReadOnlyDictionary<string, string>? avatarIds = null) => new(
        DiscordStatus.Connected,
        IsMuted,
        IsDeafened,
        _channel,
        [.. _members.Values
            .OrderByDescending(member => member.Id == SelfUserId)
            .ThenBy(member => member.Name, StringComparer.CurrentCultureIgnoreCase)
            .Select(member => new DiscordMemberState(
                member.Id,
                member.Name,
                member.Volume,
                _speaking.Contains(member.Id),
                // Tu propio micrófono y auriculares los da VOICE_SETTINGS, que cambia al instante.
                member.Id == SelfUserId ? IsMuted || IsDeafened : member.IsMuted,
                member.Id == SelfUserId ? IsDeafened : member.IsDeafened,
                member.Id == SelfUserId,
                member.AvatarHash is not null && avatarIds?.TryGetValue(member.AvatarHash, out string? avatarId) == true
                    ? avatarId
                    : null))],
        appIconId,
        InputVolume,
        // Sin canal no hay conexión de voz que mostrar.
        _channel is null ? null : _connectionState,
        _channel is null ? null : _ping);

    private static string? FirstNonEmpty(params string?[] values) =>
        values.FirstOrDefault(value => !string.IsNullOrWhiteSpace(value));

    private static string? ReadString(JsonElement element, string property) =>
        element.TryGetProperty(property, out JsonElement value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;

    private static double? ReadNumber(JsonElement element, string property) =>
        element.TryGetProperty(property, out JsonElement value) && value.ValueKind == JsonValueKind.Number
            ? value.GetDouble()
            : null;

    private static bool? ReadBool(JsonElement element, string property) =>
        element.TryGetProperty(property, out JsonElement value) && value.ValueKind is JsonValueKind.True or JsonValueKind.False
            ? value.GetBoolean()
            : null;

    private sealed record Member(string Id, string Name, int Volume, bool IsMuted, bool IsDeafened, string? AvatarHash);
}
