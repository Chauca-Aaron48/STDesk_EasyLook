package io.github.chaucaaaron48.stdesk.data.protocol

import kotlinx.serialization.SerialName
import kotlinx.serialization.Serializable
import kotlinx.serialization.json.JsonObject

/**
 * Mensajes que envía el teléfono al PC (ver protocol/PROTOCOL.md).
 *
 * `sealed interface`: la lista de tipos posibles está cerrada y la conoce el
 * compilador (como un `enum` de C++ pero en el que cada valor es una clase con sus
 * propios campos). Es el equivalente al `abstract record ClientMessage` del servidor.
 *
 * Polimorfismo en JSON: kotlinx.serialization escribe automáticamente el campo
 * "type" con el valor de @SerialName de cada clase.
 */
@Serializable
sealed interface ClientMessage

/**
 * Pide ejecutar una acción en el PC.
 *
 * @property action id completo de la acción: "integración.acción" (p. ej. "media.next").
 * @property args argumentos opcionales de la acción (p. ej. `{"level": 60}`).
 * @property requestId id opcional; si viene, el [ResultMessage] de respuesta lo repite.
 */
@Serializable
@SerialName("invoke")
data class InvokeMessage(
    val action: String,
    val args: JsonObject? = null,
    val requestId: String? = null,
) : ClientMessage
