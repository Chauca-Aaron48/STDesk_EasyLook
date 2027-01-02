package io.github.chaucaaaron48.stdesk.data

import io.github.chaucaaaron48.stdesk.data.protocol.ErrorMessage
import io.github.chaucaaaron48.stdesk.data.protocol.HelloMessage
import io.github.chaucaaaron48.stdesk.data.protocol.InvokeMessage
import io.github.chaucaaaron48.stdesk.data.protocol.ResultMessage
import io.github.chaucaaaron48.stdesk.data.protocol.StateMessage
import io.github.chaucaaaron48.stdesk.data.protocol.Topics
import kotlinx.coroutines.ExperimentalCoroutinesApi
import kotlinx.coroutines.test.TestScope
import kotlinx.coroutines.test.UnconfinedTestDispatcher
import kotlinx.coroutines.test.runTest
import kotlinx.serialization.json.JsonPrimitive
import org.junit.Assert.assertEquals
import org.junit.Assert.assertFalse
import org.junit.Assert.assertNull
import org.junit.Assert.assertThrows
import org.junit.Test

/**
 * Tests del repositorio con una conexión falsa: no hay red, solo se comprueba
 * cómo se acumulan los mensajes en el estado del deck.
 */
@OptIn(ExperimentalCoroutinesApi::class)
class DeckRepositoryTest {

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
    fun `acumula hello y estado`() = runRepositoryTest { repository ->
        val nowPlaying = JsonPrimitive("datos")

        connection.messages.emit(HelloMessage(protocolVersion = 1, serverName = "Mi PC"))
        connection.messages.emit(StateMessage(Topics.MEDIA_NOW_PLAYING, nowPlaying))

        val deck = repository.deck.value
        assertEquals("Mi PC", deck.serverName)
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
    fun `clearError borra el error ya mostrado`() = runRepositoryTest { repository ->
        connection.messages.emit(ErrorMessage("Invalid message"))

        repository.clearError()

        assertNull(repository.deck.value.lastError)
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

        assertEquals(listOf("wss://192.168.1.20:8765/ws"), connection.connectedUrls)
    }

    @Test
    fun `buildUrl respeta un puerto o una URL completa`() {
        assertEquals("wss://10.0.2.2:9000/ws", DeckRepository.buildUrl("10.0.2.2:9000"))
        assertEquals("wss://pc.local:8765/ws", DeckRepository.buildUrl("wss://pc.local:8765/ws"))
    }

    @Test
    fun `buildUrl rechaza las URL sin cifrar`() {
        for (address in listOf("ws://pc.local:8765/ws", "http://pc.local:8765", " WS://pc.local ")) {
            assertThrows(IllegalArgumentException::class.java) { DeckRepository.buildUrl(address) }
        }
    }

    @Test
    fun `normalizeAddress deja la direccion como host y puerto`() {
        assertEquals("192.168.1.20:8765", DeckRepository.normalizeAddress(" 192.168.1.20 "))
        assertEquals("192.168.1.20:9000", DeckRepository.normalizeAddress("192.168.1.20:9000"))
        assertEquals("pc.local:8765", DeckRepository.normalizeAddress("pc.local"))
        assertEquals("mi-pc:8765", DeckRepository.normalizeAddress("mi-pc"))
        assertEquals("0.0.0.0:8765", DeckRepository.normalizeAddress("0.0.0.0"))
        assertEquals("255.255.255.255:8765", DeckRepository.normalizeAddress("255.255.255.255"))
    }

    @Test
    fun `normalizeAddress rechaza IPv4 y nombres mal formados`() {
        val invalid = listOf(
            "999.999.999.999", "192.168.1.256", "192.168.1", "192.168.1.20.5", "192.168.01.20", "1..2.3",
            "pc..local", ".pc.local", "pc.local.", "-pc.local", "pc-.local", "a".repeat(64) + ".local",
            (1..64).joinToString(".") { "abc" }, // 255 caracteres
        )
        for (address in invalid) {
            assertNull(address, DeckRepository.normalizeAddress(address))
        }
    }

    @Test
    fun `normalizeAddress rechaza esquemas, rutas y puertos no validos`() {
        val invalid = listOf(
            "", "   ", "http://192.168.1.20:8765", "wss://192.168.1.20:8765/ws", "192.168.1.20/ws",
            "192.168.1.20:", "192.168.1.20:0", "192.168.1.20:70000", "192.168.1.20:abc", "pc local", "user@pc",
        )
        for (address in invalid) {
            assertNull(address, DeckRepository.normalizeAddress(address))
        }
    }

    @Test
    fun `withPort anade el puerto por defecto solo si falta`() {
        assertEquals("192.168.1.20:8765", DeckRepository.withPort(" 192.168.1.20 "))
        assertEquals("192.168.1.20:9000", DeckRepository.withPort("192.168.1.20:9000"))
    }

    @Test
    fun `httpBaseUrlOf apunta al mismo servidor sin la ruta del WebSocket`() {
        assertEquals("https://192.168.1.20:8765", DeckRepository.httpBaseUrlOf("wss://192.168.1.20:8765/ws"))
        assertEquals("https://pc.local:9000", DeckRepository.httpBaseUrlOf("wss://pc.local:9000/ws"))
        assertEquals("https://pc.local:8765", DeckRepository.httpBaseUrlOf("wss://pc.local:8765"))
    }

    @Test
    fun `httpBaseUrlOf rechaza un WebSocket sin cifrar`() {
        assertThrows(IllegalArgumentException::class.java) { DeckRepository.httpBaseUrlOf("ws://pc.local:8765/ws") }
    }

    @Test
    fun `connect guarda la direccion HTTP para descargar las caratulas`() = runRepositoryTest { repository ->
        repository.connect("10.0.2.2")

        assertEquals("https://10.0.2.2:8765", repository.deck.value.httpBaseUrl)
    }
}
