package io.github.chaucaaaron48.stdesk.data.protocol

import kotlinx.serialization.SerialName
import kotlinx.serialization.Serializable
import kotlinx.serialization.json.JsonElement

/**
 * Mensajes que envía el PC al teléfono. El campo "type" del JSON decide en qué
 * clase se convierte cada uno (ver protocol/PROTOCOL.md).
 *
 * `data class`: clase pensada para guardar datos. Kotlin genera equals, hashCode,
 * toString y copy(); es el equivalente a un `record` de C#.
 */
@Serializable
sealed interface ServerMessage

/** Primer mensaje tras conectar: versión del protocolo y catálogo de integraciones. */
@Serializable
@SerialName("hello")
data class HelloMessage(
    val protocolVersion: Int,
    val serverName: String,
    val integrations: List<IntegrationInfo> = emptyList(),
) : ServerMessage

/** Una integración del PC (media, audio...) y las acciones que ofrece. */
@Serializable
data class IntegrationInfo(
    val id: String,
    val displayName: String,
    val actions: List<ActionInfo> = emptyList(),
)

/** Una acción disponible. [id] es el id completo ("media.next"). */
@Serializable
data class ActionInfo(
    val id: String,
    val description: String = "",
)

/** Qué widgets dibujar y dónde (server-driven UI). */
@Serializable
@SerialName("layout")
data class LayoutMessage(
    val layout: DeckLayout,
) : ServerMessage

/**
 * Valor más reciente de un topic.
 *
 * [data] se deja como JSON sin convertir ([JsonElement]) porque su forma depende
 * del topic: quien conozca el topic lo convierte a su clase (p. ej. [NowPlaying]).
 */
@Serializable
@SerialName("state")
data class StateMessage(
    val topic: String,
    val data: JsonElement,
) : ServerMessage

/** Respuesta a un [InvokeMessage]. Si [ok] es false, [error] explica el motivo. */
@Serializable
@SerialName("result")
data class ResultMessage(
    val requestId: String? = null,
    val ok: Boolean,
    val error: String? = null,
) : ServerMessage

/** Error que no corresponde a ninguna petición concreta (p. ej. JSON mal formado). */
@Serializable
@SerialName("error")
data class ErrorMessage(
    val message: String,
) : ServerMessage
