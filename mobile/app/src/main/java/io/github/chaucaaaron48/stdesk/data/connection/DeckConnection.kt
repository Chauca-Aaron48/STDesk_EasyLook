package io.github.chaucaaaron48.stdesk.data.connection

import io.github.chaucaaaron48.stdesk.data.protocol.ClientMessage
import io.github.chaucaaaron48.stdesk.data.protocol.ServerMessage
import kotlinx.coroutines.flow.Flow
import kotlinx.coroutines.flow.StateFlow

/**
 * Puerto (ports & adapters): lo que la app necesita de una conexión con el PC, sin
 * decir cómo se implementa. El resto de la app depende solo de esta interfaz, así
 * que en los tests se sustituye por una falsa y nunca se abre un socket real.
 *
 * Conceptos de corrutinas (el equivalente Kotlin de async/await de C#):
 * - [StateFlow]: un valor que cambia con el tiempo y que se puede observar
 *   (siempre tiene un valor actual, como una variable con notificaciones).
 * - [Flow]: una secuencia de eventos que llegan con el tiempo (como un
 *   IAsyncEnumerable de C#).
 */
interface DeckConnection {

    /** Estado actual de la conexión. */
    val state: StateFlow<ConnectionState>

    /** Mensajes recibidos del PC, ya convertidos. Los inválidos se descartan. */
    val messages: Flow<ServerMessage>

    /**
     * Conecta con [url] (p. ej. "ws://192.168.1.20:8765/ws") y mantiene la conexión:
     * si se cae, reintenta sola hasta que se llame a [disconnect]. Si ya había una
     * conexión, la cierra primero.
     */
    fun connect(url: String)

    /** Cierra la conexión y deja de reintentar. */
    fun disconnect()

    /** Envía un mensaje. Devuelve false si ahora mismo no hay conexión. */
    fun send(message: ClientMessage): Boolean
}
