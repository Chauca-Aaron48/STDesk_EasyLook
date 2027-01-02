package io.github.chaucaaaron48.stdesk.data.pairing

import mockwebserver3.MockResponse
import mockwebserver3.MockWebServer
import okhttp3.OkHttpClient
import okhttp3.Request
import org.junit.After
import org.junit.Assert.assertEquals
import org.junit.Assert.assertNull
import org.junit.Before
import org.junit.Test

class AuthInterceptorTest {

    private val server = MockWebServer()
    private val store = InMemoryPairingStore()
    private val client = OkHttpClient.Builder().addInterceptor(AuthInterceptor(store)).build()

    @Before
    fun setUp() = server.start()

    @After
    fun tearDown() = server.close()

    @Test
    fun `anade el token a las peticiones al PC emparejado`() {
        store.saved = PairedServer("${server.hostName}:${server.port}", FINGERPRINT, "mi-token")

        assertEquals("Bearer mi-token", authorizationSentTo("/assets/abc"))
    }

    @Test
    fun `no envia el token a otra direccion`() {
        store.saved = PairedServer("${server.hostName}:${server.port + 1}", FINGERPRINT, "mi-token")

        assertNull(authorizationSentTo("/assets/abc"))
    }

    @Test
    fun `sin emparejar no anade nada`() {
        assertNull(authorizationSentTo("/assets/abc"))
    }

    private fun authorizationSentTo(path: String): String? {
        server.enqueue(MockResponse.Builder().code(404).build())
        client.newCall(Request.Builder().url(server.url(path)).build()).execute().close()
        return server.takeRequest().headers["Authorization"]
    }

    private companion object {
        const val FINGERPRINT = "v6zYhO3UJ4PlU7nPzZYUCJ16P5dsrps0qbLNUbBXRrg"
    }
}

/** Almacén en memoria en lugar del Keystore (que necesita un móvil). */
class InMemoryPairingStore(var saved: PairedServer? = null) : PairingStore {
    override fun load() = saved

    override fun save(server: PairedServer) {
        saved = server
    }

    override fun clear() {
        saved = null
    }
}
