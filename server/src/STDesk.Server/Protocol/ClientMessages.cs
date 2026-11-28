using System.Text.Json;
using System.Text.Json.Serialization;

namespace STDesk.Server.Protocol;

/// <summary>
/// Mensajes que envía el teléfono al PC.
/// </summary>
/// <remarks>
/// Polimorfismo en JSON: el campo "type" decide en qué clase se convierte el mensaje.
/// <c>{"type":"invoke", ...}</c> → <see cref="InvokeMessage"/>. Para añadir un tipo nuevo se
/// crea el record y se añade una línea <c>[JsonDerivedType]</c>.
/// </remarks>
[JsonPolymorphic(TypeDiscriminatorPropertyName = "type")]
[JsonDerivedType(typeof(InvokeMessage), "invoke")]
internal abstract record ClientMessage;

/// <summary>Pide ejecutar una acción.</summary>
/// <param name="Action">Id completo de la acción: "integración.acción" (p. ej. "media.next").</param>
/// <param name="Args">Argumentos opcionales de la acción (p. ej. <c>{"level": 60}</c>).</param>
/// <param name="RequestId">
/// Id opcional elegido por el cliente. Si viene, la respuesta <see cref="ResultMessage"/> lo
/// repite, para que el teléfono sepa a qué petición corresponde.
/// </param>
internal sealed record InvokeMessage(string Action, JsonElement? Args = null, string? RequestId = null)
    : ClientMessage;
