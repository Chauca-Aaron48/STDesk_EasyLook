package io.github.chaucaaaron48.stdesk.data

import io.github.chaucaaaron48.stdesk.data.connection.ConnectionState
import io.github.chaucaaaron48.stdesk.data.connection.DeckConnection
import io.github.chaucaaaron48.stdesk.data.protocol.ErrorMessage
import io.github.chaucaaaron48.stdesk.data.protocol.HelloMessage
import io.github.chaucaaaron48.stdesk.data.protocol.InvokeMessage
import io.github.chaucaaaron48.stdesk.data.protocol.ProtocolCodec
import io.github.chaucaaaron48.stdesk.data.protocol.ResultMessage
import io.github.chaucaaaron48.stdesk.data.protocol.ServerMessage
import io.github.chaucaaaron48.stdesk.data.protocol.StateMessage
import io.github.chaucaaaron48.stdesk.di.ApplicationScope
import javax.inject.Inject
import javax.inject.Singleton
import kotlinx.coroutines.CoroutineScope
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.StateFlow
import kotlinx.coroutines.flow.asStateFlow
import kotlinx.coroutines.flow.update
import kotlinx.coroutines.launch
import kotlinx.serialization.json.JsonElement
import kotlinx.serialization.json.JsonObject

/**
 * Todo lo que la app sabe del PC en este momento: nombre y último valor de cada
 * topic de estado.
 */
data class DeckState(
    val serverName: String? = null,
    /** false si el PC habla una versión del protocolo que esta app no entiende. */
    val isProtocolSupported: Boolean = true,
    /** Dirección HTTPS del PC ("https://192.168.1.20:8765"), para descargar carátulas. */
    val httpBaseUrl: String? = null,
    /** Último valor de cada topic, p. ej. "media.nowPlaying" → {...}. */
    val topics: Map<String, JsonElement> = emptyMap(),
    /** Último error que envió el PC (acción desconocida, mensaje inválido...). */
    val lastError: String? = null,
)

/**
 * Única fuente de verdad del deck para la UI (patrón Repository).
 *
 * Escucha los mensajes de [DeckConnection] y los acumula en [deck]. Las pantallas
 * no hablan con el socket: observan [deck] y [connectionState], y llaman a
 * [connect] o [invoke].
 */
@Singleton
class DeckRepository @Inject constructor(
    private val connection: DeckConnection,
    @ApplicationScope scope: CoroutineScope,
) {
    val connectionState: StateFlow<ConnectionState> = connection.state

    private val _deck = MutableStateFlow(DeckState())
    val deck: StateFlow<DeckState> = _deck.asStateFlow()

    init {
        // Empieza a escuchar en cuanto se crea, para no perder el hello ni el
        // estado inicial, que el PC envía nada más conectar.
        scope.launch {
            connection.messages.collect { message -> handle(message) }
        }
    }

    /**
     * Conecta con el PC. [address] puede ser solo la IP ("192.168.1.20"), IP y
     * puerto ("192.168.1.20:9000") o la URL completa ("wss://...").
     */
    fun connect(address: String) {
        val url = buildUrl(address)
        _deck.update { it.copy(httpBaseUrl = httpBaseUrlOf(url)) }
        connection.connect(url)
    }

    /** Desconecta y olvida el deck actual. */
    fun disconnect() {
        connection.disconnect()
        _deck.value = DeckState()
    }

    /**
     * Pide al PC que ejecute [action] (p. ej. "media.next") con sus [args] opcionales
     * (p. ej. `{"source": "spotify"}`). False si no hay conexión.
     */
    fun invoke(action: String, args: JsonObject? = null): Boolean =
        connection.send(InvokeMessage(action = action, args = args))

    /** La UI llama a esto después de mostrar [DeckState.lastError], para no mostrarlo dos veces. */
    fun clearError() {
        _deck.update { it.copy(lastError = null) }
    }

    /**
     * Aplica un mensaje del PC al estado.
     *
     * `update { }` modifica el StateFlow de forma atómica. `copy()` crea una copia
     * de la data class cambiando solo los campos indicados (el estado es inmutable:
     * nunca se modifica, se reemplaza, igual que con `with` en los records de C#).
     *
     * No se borra el deck al perder la conexión: al reconectar, el PC vuelve a
     * enviar el estado, y mientras tanto la UI puede seguir mostrándolo.
     */
    private fun handle(message: ServerMessage) {
        when (message) {
            is HelloMessage -> _deck.update {
                it.copy(
                    serverName = message.serverName,
                    isProtocolSupported = message.protocolVersion == ProtocolCodec.PROTOCOL_VERSION,
                )
            }

            is StateMessage -> _deck.update { it.copy(topics = it.topics + (message.topic to message.data)) }

            is ResultMessage -> if (!message.ok) {
                _deck.update { it.copy(lastError = message.error ?: "La acción falló") }
            }

            is ErrorMessage -> _deck.update { it.copy(lastError = message.message) }
        }
    }

    companion object {
        /** Puerto por defecto del servidor (ver protocol/PROTOCOL.md). */
        const val DEFAULT_PORT = 8765

        /** Ruta del WebSocket en el servidor. */
        const val WEB_SOCKET_PATH = "/ws"

        /** Convierte lo que escribe el usuario en la URL completa del WebSocket (siempre cifrado). */
        fun buildUrl(address: String): String {
            val trimmed = address.trim()
            return when {
                trimmed.startsWith("ws://") || trimmed.startsWith("wss://") -> trimmed
                else -> "wss://${withPort(trimmed)}$WEB_SOCKET_PATH"
            }
        }

        /** "192.168.1.20" → "192.168.1.20:8765"; si ya trae puerto, se deja igual. */
        fun withPort(address: String): String {
            val trimmed = address.trim()
            return if (':' in trimmed) trimmed else "$trimmed:$DEFAULT_PORT"
        }

        /**
         * Dirección HTTP del mismo servidor que la URL del WebSocket:
         * "wss://192.168.1.20:8765/ws" → "https://192.168.1.20:8765".
         */
        fun httpBaseUrlOf(webSocketUrl: String): String {
            val http = when {
                webSocketUrl.startsWith("wss://") -> "https://" + webSocketUrl.removePrefix("wss://")
                else -> "http://" + webSocketUrl.removePrefix("ws://")
            }
            // Se quita la ruta (/ws): las imágenes están en /assets/{id}, en la raíz del servidor.
            val hostEnd = http.indexOf('/', startIndex = http.indexOf("://") + 3)
            return if (hostEnd == -1) http else http.substring(0, hostEnd)
        }
    }
}
