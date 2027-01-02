package io.github.chaucaaaron48.stdesk.data.pairing

import io.github.chaucaaaron48.stdesk.di.ConnectionModule
import kotlinx.coroutines.test.runTest
import mockwebserver3.MockResponse
import mockwebserver3.MockWebServer
import okhttp3.tls.HandshakeCertificates
import okhttp3.tls.HeldCertificate
import org.junit.After
import org.junit.Assert.assertEquals
import org.junit.Assert.assertNull
import org.junit.Assert.assertTrue
import org.junit.Before
import org.junit.Test

/** Emparejar contra un servidor HTTPS de prueba con su propio certificado, como el PC. */
class OkHttpPairingClientTest {

    private val certificate = HeldCertificate.Builder().commonName("STDesk Test").build()
    private val fingerprint = PinnedTrustManager.fingerprintOf(certificate.certificate)
    private val server = MockWebServer()
    private val store = InMemoryPairingStore()

    // El mismo cliente que usa la app, con AuthInterceptor y la huella del PC guardado.
    private val pairingClient = OkHttpPairingClient(ConnectionModule.provideOkHttpClient(store))

    @Before
    fun setUp() {
        server.useHttps(HandshakeCertificates.Builder().heldCertificate(certificate).build().sslSocketFactory())
        server.start()
    }

    @After
    fun tearDown() = server.close()

    @Test
    fun `no envia el token del PC guardado aunque el QR nuevo apunte a la misma direccion`() = runTest {
        // Otro PC (otra huella) estaba emparejado en la misma IP y puerto.
        store.saved = PairedServer("${server.hostName}:${server.port}", OTHER_FINGERPRINT, "token-anterior")
        server.enqueue(MockResponse.Builder().body("""{"deviceId":"d1","token":"token-nuevo"}""").build())

        val paired = pairingClient.pair(invite(fingerprint), "Pixel")

        assertEquals("token-nuevo", paired.token)
        assertEquals(fingerprint, paired.fingerprint)
        assertNull(server.takeRequest().headers["Authorization"])
    }

    @Test
    fun `con otra huella no llega a enviar nada`() = runTest {
        store.saved = PairedServer("${server.hostName}:${server.port}", fingerprint, "token-anterior")

        val error = runCatching { pairingClient.pair(invite(OTHER_FINGERPRINT), "Pixel") }.exceptionOrNull()

        assertTrue(error is PairingException)
        assertEquals(0, server.requestCount)
    }

    private fun invite(expectedFingerprint: String) =
        PairingInvite(listOf(server.hostName), server.port, "123456", expectedFingerprint)

    private companion object {
        const val OTHER_FINGERPRINT = "v6zYhO3UJ4PlU7nPzZYUCJ16P5dsrps0qbLNUbBXRrg"
    }
}
