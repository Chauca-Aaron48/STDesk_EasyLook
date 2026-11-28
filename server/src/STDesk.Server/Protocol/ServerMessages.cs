using System.Text.Json;
using System.Text.Json.Serialization;

namespace STDesk.Server.Protocol;

/// <summary>Mensajes que envía el PC al teléfono. El campo "type" indica cuál es.</summary>
[JsonPolymorphic(TypeDiscriminatorPropertyName = "type")]
[JsonDerivedType(typeof(HelloMessage), "hello")]
[JsonDerivedType(typeof(LayoutMessage), "layout")]
[JsonDerivedType(typeof(StateMessage), "state")]
[JsonDerivedType(typeof(ResultMessage), "result")]
[JsonDerivedType(typeof(ErrorMessage), "error")]
internal abstract record ServerMessage;

/// <summary>
/// Primer mensaje tras conectar: versión del protocolo y catálogo de integraciones con sus acciones.
/// </summary>
internal sealed record HelloMessage(
    int ProtocolVersion,
    string ServerName,
    IReadOnlyList<IntegrationInfo> Integrations) : ServerMessage;

/// <summary>Descripción de una integración dentro de <see cref="HelloMessage"/>.</summary>
internal sealed record IntegrationInfo(string Id, string DisplayName, IReadOnlyList<ActionInfo> Actions);

/// <summary>Descripción de una acción. <paramref name="Id"/> es el id completo ("media.next").</summary>
internal sealed record ActionInfo(string Id, string Description);

/// <summary>
/// Qué widgets debe dibujar la app y dónde (server-driven UI). El servidor no interpreta su
/// contenido: lo lee de layout.json y lo reenvía tal cual.
/// </summary>
internal sealed record LayoutMessage(JsonElement Layout) : ServerMessage;

/// <summary>Valor más reciente de un topic (p. ej. "media.nowPlaying").</summary>
internal sealed record StateMessage(string Topic, JsonElement Data) : ServerMessage;

/// <summary>Respuesta a un <see cref="InvokeMessage"/>.</summary>
internal sealed record ResultMessage(string? RequestId, bool Ok, string? Error = null) : ServerMessage;

/// <summary>Error que no corresponde a ninguna petición concreta (p. ej. JSON inválido).</summary>
internal sealed record ErrorMessage(string Message) : ServerMessage;
