package io.github.chaucaaaron48.stdesk.data

import io.github.chaucaaaron48.stdesk.data.connection.ConnectionState
import io.github.chaucaaaron48.stdesk.data.connection.DeckConnection
import io.github.chaucaaaron48.stdesk.data.protocol.ClientMessage
import io.github.chaucaaaron48.stdesk.data.protocol.DeckLayout
import io.github.chaucaaaron48.stdesk.data.protocol.ErrorMessage
import io.github.chaucaaaron48.stdesk.data.protocol.HelloMessage
import io.github.chaucaaaron48.stdesk.data.protocol.InvokeMessage
import io.github.chaucaaaron48.stdesk.data.protocol.LayoutMessage
import io.github.chaucaaaron48.stdesk.data.protocol.ResultMessage
import io.github.chaucaaaron48.stdesk.data.protocol.ServerMessage
import io.github.chaucaaaron48.stdesk.data.protocol.StateMessage
import io.github.chaucaaaron48.stdesk.data.protocol.Topics
import kotlinx.coroutines.ExperimentalCoroutinesApi
import kotlinx.coroutines.flow.MutableSharedFlow
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.test.TestScope
import kotlinx.coroutines.test.UnconfinedTestDispatcher
import kotlinx.coroutines.test.runTest
import kotlinx.serialization.json.JsonPrimitive
import org.junit.Assert.assertEquals
import org.junit.Assert.assertFalse
import org.junit.Assert.assertNull
import org.junit.Test

/**
 * Tests del repositorio con una conexión falsa: no hay red, solo se comprueba
 * cómo se acumulan los mensajes en el estado del deck.
 */
@OptIn(ExperimentalCoroutinesApi::class)
class DeckRepositoryTest {

    /** Conexión falsa: los tests deciden qué mensajes "llegan del PC". */
    private class FakeDeckConnection : DeckConnection {
        override val state = MutableStateFlow<ConnectionState>(ConnectionState.Disconnected())
        override val messages = MutableSharedFlow<ServerMessage>()
        val connectedUrls = mutableListOf<String>()
        val sent = mutableListOf<ClientMessage>()
        var isOpen = true

        override fun connect(url: String) {
            connectedUrls += url
        }

        override fun disconnect() {
            state.value = ConnectionState.Disconnected()
        }

        override fun send(message: ClientMessage): Boolean {
            if (isOpen) sent += message
            return isOpen
        }
    }

    private val connection = FakeDeckConnection()

    /**
     * Crea el repositorio dentro del test. UnconfinedTestDispatcher ejecuta las
     * corrutinas al instante, así que cada mensaje emitido ya está aplicado en la
     * línea siguiente del test.
     */
    private fun runRepositoryTest(body: suspend TestScope.(DeckRepository) -> Unit) =
        runTest(UnconfinedTestDispatcher()) {
            val repository = DeckRepository(connection, backgroundScope)
            body(repository)
        }

    @Test
    fun `acumula hello, layout y estado`() = runRepositoryTest { repository ->
        val layout = DeckLayout(columns = 4, rows = 3)
        val nowPlaying = JsonPrimitive("datos")

        connection.messages.emit(HelloMessage(protocolVersion = 1, serverName = "Mi PC"))
        connection.messages.emit(LayoutMessage(layout))
        connection.messages.emit(StateMessage(Topics.MEDIA_NOW_PLAYING, nowPlaying))

        val deck = repository.deck.value
        assertEquals("Mi PC", deck.serverName)
        assertEquals(layout, deck.layout)
        assertEquals(nowPlaying, deck.topics[Topics.MEDIA_NOW_PLAYING])
    }

    @Test
    fun `detecta una version del protocolo no soportada`() = runRepositoryTest { repository ->
        connection.messages.emit(HelloMessage(protocolVersion = 99, serverName = "PC del futuro"))

        assertFalse(repository.deck.value.isProtocolSupported)
    }

    @Test
    fun `guarda el error de una accion fallida y de un mensaje de error`() = runRepositoryTest { repository ->
        connection.messages.emit(ResultMessage(ok = false, error = "Unknown action"))
        assertEquals("Unknown action", repository.deck.value.lastError)

        connection.messages.emit(ErrorMessage("Invalid message"))
        assertEquals("Invalid message", repository.deck.value.lastError)
    }

    @Test
    fun `invoke envia la accion por la conexion`() = runRepositoryTest { repository ->
        val sent = repository.invoke("media.playPause")

        assertEquals(true, sent)
        assertEquals(listOf(InvokeMessage(action = "media.playPause")), connection.sent)
    }

    @Test
    fun `disconnect olvida el deck`() = runRepositoryTest { repository ->
        connection.messages.emit(HelloMessage(protocolVersion = 1, serverName = "Mi PC"))

        repository.disconnect()

        assertNull(repository.deck.value.serverName)
    }

    @Test
    fun `connect convierte la IP en la URL completa`() = runRepositoryTest { repository ->
        repository.connect(" 192.168.1.20 ")

        assertEquals(listOf("ws://192.168.1.20:8765/ws"), connection.connectedUrls)
    }

    @Test
    fun `buildUrl respeta un puerto o una URL completa`() {
        assertEquals("ws://10.0.2.2:9000/ws", DeckRepository.buildUrl("10.0.2.2:9000"))
        assertEquals("ws://pc.local:8765/ws", DeckRepository.buildUrl("ws://pc.local:8765/ws"))
    }
}
