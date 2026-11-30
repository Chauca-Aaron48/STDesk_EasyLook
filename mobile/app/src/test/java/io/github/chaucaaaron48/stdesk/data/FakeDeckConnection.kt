package io.github.chaucaaaron48.stdesk.data

import io.github.chaucaaaron48.stdesk.data.connection.ConnectionState
import io.github.chaucaaaron48.stdesk.data.connection.DeckConnection
import io.github.chaucaaaron48.stdesk.data.protocol.ClientMessage
import io.github.chaucaaaron48.stdesk.data.protocol.ServerMessage
import kotlinx.coroutines.flow.MutableSharedFlow
import kotlinx.coroutines.flow.MutableStateFlow

/**
 * Conexión falsa para tests: no abre ningún socket. Los tests deciden qué mensajes
 * "llegan del PC" (emitiendo en [messages]) y comprueban qué se envió ([sent]).
 */
class FakeDeckConnection : DeckConnection {
    override val state = MutableStateFlow<ConnectionState>(ConnectionState.Disconnected())
    override val messages = MutableSharedFlow<ServerMessage>()

    val connectedUrls = mutableListOf<String>()
    val sent = mutableListOf<ClientMessage>()

    override fun connect(url: String) {
        connectedUrls += url
        state.value = ConnectionState.Connecting(url, attempt = 1)
    }

    override fun disconnect() {
        state.value = ConnectionState.Disconnected()
    }

    override fun send(message: ClientMessage): Boolean {
        sent += message
        return true
    }
}
