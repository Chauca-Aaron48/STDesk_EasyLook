using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace STDesk.Server.Protocol;

/// <summary>
/// Configuración JSON única para todo el protocolo. Ver protocol/PROTOCOL.md en la raíz del repo.
/// </summary>
internal static class ProtocolJson
{
    /// <summary>
    /// Versión del protocolo. Se incrementa SOLO al hacer cambios incompatibles, para que la app
    /// móvil pueda detectar que habla con un servidor que no entiende.
    /// </summary>
    public const int Version = 1;

    public static JsonSerializerOptions Options { get; } = CreateOptions();

    /// <summary>Serializa un mensaje del servidor a bytes UTF-8, listos para enviar por el socket.</summary>
    /// <remarks>
    /// Se serializa como <see cref="ServerMessage"/> (la clase base) a propósito: así el
    /// serializador añade el campo "type" que identifica el tipo de mensaje.
    /// </remarks>
    public static byte[] Serialize(ServerMessage message) =>
        JsonSerializer.SerializeToUtf8Bytes(message, Options);

    private static JsonSerializerOptions CreateOptions()
    {
        // "Web" = nombres en camelCase y comparación de propiedades sin distinguir mayúsculas.
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web)
        {
            // Acepta "type" en cualquier posición del objeto, no solo como primera propiedad.
            AllowOutOfOrderMetadataProperties = true,

            // Si un campo obligatorio (no nullable) falta o viene null, el mensaje se rechaza
            // en lugar de producir un objeto a medio rellenar.
            RespectNullableAnnotations = true,
            RespectRequiredConstructorParameters = true,

            // No se envían campos null: mensajes más cortos.
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,

            // Por defecto .NET escapa tildes, apóstrofes, "+", etc. ("Canción") pensando en
            // JSON incrustado en HTML. Aquí el JSON solo viaja por WebSocket, así que se envía
            // el texto tal cual: más legible y más corto.
            Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        };

        // Congela la configuración: a partir de aquí nadie puede modificarla por accidente.
        options.MakeReadOnly(populateMissingResolver: true);
        return options;
    }
}
