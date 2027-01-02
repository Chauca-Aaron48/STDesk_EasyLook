package io.github.chaucaaaron48.stdesk.data.connection

import io.github.chaucaaaron48.stdesk.data.protocol.HelloMessage
import io.github.chaucaaaron48.stdesk.data.protocol.InvokeMessage
import java.util.concurrent.LinkedBlockingQueue
import java.util.concurrent.TimeUnit
import kotlinx.coroutines.CoroutineScope
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.SupervisorJob
import kotlinx.coroutines.async
import kotlinx.coroutines.cancel
import kotlinx.coroutines.flow.first
import kotlinx.coroutines.runBlocking
import kotlinx.coroutines.withTimeout
import mockwebserver3.MockResponse
import mockwebserver3.MockWebServer
import okhttp3.OkHttpClient
import okhttp3.Response
import okhttp3.WebSocket
import okhttp3.WebSocketListener
import org.junit.After
import org.junit.Assert.assertEquals
import org.junit.Assert.assertFalse
import org.junit.Assert.assertTrue
import org.junit.Before
import org.junit.Test

/**
 * Tests del adaptador con un servidor WebSocket real pero local (MockWebServer),
 * que hace el papel del PC.
 */
class OkHttpDeckConnectionTest {

    private val server = MockWebServer()
    private val scope = CoroutineScope(SupervisorJob() + Dispatchers.IO)

    // Esperas cortas para que el test de reconexión no tarde segundos.
    private val connection = OkHttpDeckConnection(
        client = OkHttpClient(),
        scope = scope,
        reconnectPolicy = ReconnectPolicy(initialDelayMillis = 50, maxDelayMillis = 50),
    )

    /** Lo que el "PC" falso recibe del teléfono. */
    private val receivedByServer = LinkedBlockingQueue<String>()

    /** "PC" falso: al conectar envía un hello y guarda todo lo que recibe. */
    private val fakePc = object : WebSocketListener() {
        override fun onOpen(webSocket: WebSocket, response: Response) {
            webSocket.send("""{"type":"hello","protocolVersion":1,"serverName":"Test PC"}""")
        }

        override fun onMessage(webSocket: WebSocket, text: String) {
            receivedByServer.add(text)
        }

        // Como el servidor real: cuando el teléfono pide cerrar, responde al cierre.
        // Sin esto, MockWebServer no puede apagarse al final del test.
        override fun onClosing(webSocket: WebSocket, code: Int, reason: String) {
            webSocket.close(code, null)
        }
    }

    private val serverUrl: String
        get() = server.url("/ws").toString().replaceFirst("http", "ws")

    @Before
    fun setUp() = server.start()

    @After
    fun tearDown() {
        connection.disconnect()
        scope.cancel()
        server.close()
    }

    @Test
    fun `conecta, recibe el hello y envia acciones`() = runBlocking {
        server.enqueue(MockResponse.Builder().webSocketUpgrade(fakePc).build())

        // Se empieza a escuchar ANTES de conectar para no perder el hello.
        val firstMessage = async { connection.messages.first() }
        connection.connect(serverUrl)

        val hello = withTimeout(TIMEOUT_MILLIS) { firstMessage.await() }
        assertEquals("Test PC", (hello as HelloMessage).serverName)
        assertTrue(connection.state.value is ConnectionState.Connected)

        assertTrue(connection.send(InvokeMessage(action = "media.next")))
        assertEquals(
            """{"type":"invoke","action":"media.next"}""",
            receivedByServer.poll(TIMEOUT_MILLIS, TimeUnit.MILLISECONDS),
        )
    }

    @Test
    fun `reintenta si el primer intento falla`() = runBlocking {
        // Primer intento: el "PC" responde con error. Segundo: acepta el WebSocket.
        server.enqueue(MockResponse.Builder().code(503).build())
        server.enqueue(MockResponse.Builder().webSocketUpgrade(fakePc).build())

        connection.connect(serverUrl)

        withTimeout(TIMEOUT_MILLIS) {
            connection.state.first { it is ConnectionState.Connected }
        }
        assertEquals(2, server.requestCount)
    }

    @Test
    fun `deja de reintentar si el PC no reconoce el movil`() = runBlocking {
        // 401: el PC olvidó este móvil. Reintentar no sirve: hay que volver a escanear el QR.
        server.enqueue(MockResponse.Builder().code(401).build())
        server.enqueue(MockResponse.Builder().webSocketUpgrade(fakePc).build())

        connection.connect(serverUrl)

        // El estado inicial también es Disconnected (sin error): se espera al que trae el motivo.
        val state = withTimeout(TIMEOUT_MILLIS) {
            connection.state.first { it is ConnectionState.Disconnected && it.error != null }
        }
        assertTrue((state as ConnectionState.Disconnected).error!!.contains("QR"))
        assertEquals(1, server.requestCount)
    }

    @Test
    fun `send devuelve false si no hay conexion`() {
        assertFalse(connection.send(InvokeMessage(action = "media.next")))
    }

    @Test
    fun `una direccion invalida deja el estado desconectado con error`() {
        connection.connect("esto no es una url")

        val state = connection.state.value
        assertTrue(state is ConnectionState.Disconnected && state.error != null)
    }

    private companion object {
        const val TIMEOUT_MILLIS = 5_000L
    }
}
