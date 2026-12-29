package io.github.chaucaaaron48.stdesk.data.protocol

import kotlinx.serialization.DeserializationStrategy
import kotlinx.serialization.SerializationException
import kotlinx.serialization.json.Json
import kotlinx.serialization.json.JsonElement

/**
 * Convierte los mensajes del protocolo entre texto JSON y clases Kotlin.
 *
 * Es el único sitio de la app que conoce los detalles de JSON (equivalente a
 * ProtocolJson del servidor). El resto del código trabaja con clases tipadas.
 *
 * `object`: singleton creado por Kotlin, sin estado mutable (como una clase con
 * solo miembros `static` en C++).
 */
object ProtocolCodec {

    /** Versión del protocolo que entiende esta app. Se compara con [HelloMessage.protocolVersion]. */
    const val PROTOCOL_VERSION = 1

    /** Configuración de JSON compartida por todos los mensajes. */
    val json: Json = Json {
        // El servidor puede añadir campos opcionales nuevos sin cambiar de versión:
        // la app los ignora en lugar de fallar.
        ignoreUnknownKeys = true
        // Igual que el servidor: los campos null no se escriben.
        explicitNulls = false
        // Nombre del campo que indica el tipo de mensaje (es el valor por defecto,
        // pero se deja explícito porque es parte del contrato).
        classDiscriminator = "type"
    }

    /** Convierte un mensaje del teléfono a texto JSON listo para enviar. */
    fun encode(message: ClientMessage): String =
        // Se usa el serializador de la interfaz (no el de InvokeMessage) para que
        // el JSON incluya el campo "type".
        json.encodeToString(ClientMessage.serializer(), message)

    /**
     * Convierte el texto recibido del PC en un mensaje.
     *
     * @return el mensaje, o `null` si el JSON está mal formado o su "type" es
     * desconocido (p. ej. un servidor más nuevo). Un mensaje inválido no debe
     * tumbar la conexión: quien llama decide si lo registra y sigue.
     */
    fun decode(text: String): ServerMessage? =
        try {
            json.decodeFromString(ServerMessage.serializer(), text)
        } catch (_: SerializationException) {
            null
        } catch (_: IllegalArgumentException) {
            null // JSON con forma inesperada (p. ej. un array donde va un objeto)
        }

    /** Convierte los datos de un topic de estado a [NowPlaying]; `null` si no encajan. */
    fun decodeNowPlaying(data: JsonElement): NowPlaying? = decodeOrNull(NowPlaying.serializer(), data)

    /** Convierte los datos del topic "media.sessions" a [MediaSessions]; `null` si no encajan. */
    fun decodeMediaSessions(data: JsonElement): MediaSessions? = decodeOrNull(MediaSessions.serializer(), data)

    /** Convierte los datos del topic "audio.sessions" a [AudioSessions]; `null` si no encajan. */
    fun decodeAudioSessions(data: JsonElement): AudioSessions? = decodeOrNull(AudioSessions.serializer(), data)

    /** Convierte los datos del topic "pip.window" a [PipWindow]; `null` si no encajan. */
    fun decodePipWindow(data: JsonElement): PipWindow? = decodeOrNull(PipWindow.serializer(), data)

    /** Convierte los datos del topic "discord.voice" a [DiscordVoice]; `null` si no encajan. */
    fun decodeDiscordVoice(data: JsonElement): DiscordVoice? = decodeOrNull(DiscordVoice.serializer(), data)

    /**
     * Convierte JSON a [T] sin lanzar excepciones.
     *
     * `<T>` es un genérico, como una plantilla de C++ (template<typename T>).
     */
    private fun <T> decodeOrNull(deserializer: DeserializationStrategy<T>, data: JsonElement): T? =
        try {
            json.decodeFromJsonElement(deserializer, data)
        } catch (_: SerializationException) {
            null
        } catch (_: IllegalArgumentException) {
            null
        }
}
