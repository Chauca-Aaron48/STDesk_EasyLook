package io.github.chaucaaaron48.stdesk.data.pairing

import java.security.cert.CertificateException
import java.security.cert.CertificateFactory
import java.security.cert.X509Certificate
import org.junit.Assert.assertEquals
import org.junit.Assert.assertThrows
import org.junit.Test

class PinnedTrustManagerTest {

    private val certificate: X509Certificate =
        CertificateFactory.getInstance("X.509").generateCertificate(TEST_CERTIFICATE_PEM.byteInputStream())
            as X509Certificate

    @Test
    fun `la huella se calcula igual que en el servidor`() {
        // Calculada aparte con openssl: SHA-256 del DER en Base64 URL sin relleno, como el servidor.
        assertEquals(TEST_FINGERPRINT, PinnedTrustManager.fingerprintOf(certificate))
    }

    @Test
    fun `acepta el certificado con la huella emparejada`() {
        PinnedTrustManager { TEST_FINGERPRINT }.checkServerTrusted(arrayOf(certificate), "ECDHE_ECDSA")
    }

    @Test
    fun `rechaza un certificado con otra huella`() {
        val manager = PinnedTrustManager { "A".repeat(43) }

        assertThrows(FingerprintMismatchException::class.java) {
            manager.checkServerTrusted(arrayOf(certificate), "ECDHE_ECDSA")
        }
    }

    @Test
    fun `sin emparejar rechaza cualquier certificado`() {
        val manager = PinnedTrustManager { null }

        assertThrows(FingerprintMismatchException::class.java) {
            manager.checkServerTrusted(arrayOf(certificate), "ECDHE_ECDSA")
        }
    }

    @Test
    fun `rechaza una cadena vacia`() {
        assertThrows(CertificateException::class.java) {
            PinnedTrustManager { TEST_FINGERPRINT }.checkServerTrusted(emptyArray(), "ECDHE_ECDSA")
        }
    }

    private companion object {
        /** Certificado autofirmado solo para tests (como el que genera el PC), sin uso real. */
        const val TEST_CERTIFICATE_PEM = """-----BEGIN CERTIFICATE-----
MIIBgzCCASmgAwIBAgIUbTw3QjsFT2kP7Ar8KGV3ZtJ+FwswCgYIKoZIzj0EAwIw
FjEUMBIGA1UEAwwLU1REZXNrIFRlc3QwIBcNMjcwMTAyMDMwNjMwWhgPMjEyNjEy
MDkwMzA2MzBaMBYxFDASBgNVBAMMC1NURGVzayBUZXN0MFkwEwYHKoZIzj0CAQYI
KoZIzj0DAQcDQgAEVMR9AZPtG1iQ7Eg4ZTIW1sQzxxCTHnEDt/Y7CnQU3qkICa6M
b2p6enDRBiim8viPfUh2fOPaKqUZZ2+gsy9quKNTMFEwHQYDVR0OBBYEFAkuwSAi
+c5DuvXsOpEUd/Nnv/p+MB8GA1UdIwQYMBaAFAkuwSAi+c5DuvXsOpEUd/Nnv/p+
MA8GA1UdEwEB/wQFMAMBAf8wCgYIKoZIzj0EAwIDSAAwRQIhAOpt8b8qM4M06SWF
YzDrhtd9Wm17KNDTN0O4XmIQWpvLAiATiOc2CYpfClc35DTIgxHJD75f0d7YlNBd
ENsUHAfPYw==
-----END CERTIFICATE-----"""

        const val TEST_FINGERPRINT = "tO97tfffa2LGCL_KNaJr8H8O8c6V3tJmYD0GEHJViUw"
    }
}
