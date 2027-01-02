package io.github.chaucaaaron48.stdesk.data.pairing

import android.annotation.SuppressLint
import java.security.MessageDigest
import java.security.cert.CertificateException
import java.security.cert.X509Certificate
import java.util.Base64
import javax.net.ssl.SSLContext
import javax.net.ssl.X509TrustManager
import okhttp3.OkHttpClient

/** El PC presentó un certificado distinto del emparejado (u otro equipo se hace pasar por él). */
class FingerprintMismatchException(message: String) : CertificateException(message)

/**
 * Acepta solo el certificado cuya huella coincide con la del emparejamiento (*certificate pinning*).
 *
 * El certificado del PC lo crea el propio PC (no lo firma ninguna autoridad), así que la
 * comprobación normal de Android lo rechazaría. Esta es más estricta: no vale ningún otro
 * certificado, ni siquiera uno "de verdad" de una autoridad reconocida.
 *
 * `CertificatePinner` de OkHttp no sirve aquí: compara la huella DESPUÉS de la comprobación
 * normal, que un certificado propio nunca pasa.
 *
 * @param expectedFingerprint huella esperada; se pide en cada conexión porque cambia al emparejar.
 */
@SuppressLint("CustomX509TrustManager")
class PinnedTrustManager(private val expectedFingerprint: () -> String?) : X509TrustManager {

    override fun checkServerTrusted(chain: Array<out X509Certificate>?, authType: String?) {
        val certificate = chain?.firstOrNull() ?: throw CertificateException("El PC no envió ningún certificado")
        val expected = expectedFingerprint()
            ?: throw FingerprintMismatchException("El móvil no está emparejado con ningún PC")

        // Comparación en tiempo constante, como en el servidor.
        if (!MessageDigest.isEqual(fingerprintOf(certificate).toByteArray(), expected.toByteArray())) {
            throw FingerprintMismatchException("El certificado del PC no coincide con el emparejado")
        }
    }

    override fun checkClientTrusted(chain: Array<out X509Certificate>?, authType: String?) {
        throw CertificateException("La app no acepta conexiones entrantes")
    }

    override fun getAcceptedIssuers(): Array<X509Certificate> = emptyArray()

    companion object {
        /** Huella SHA-256 del certificado completo en Base64 URL sin relleno, igual que el servidor. */
        fun fingerprintOf(certificate: X509Certificate): String =
            Base64.getUrlEncoder().withoutPadding()
                .encodeToString(MessageDigest.getInstance("SHA-256").digest(certificate.encoded))

        /**
         * Configura [builder] para conectarse solo al PC de [expectedFingerprint].
         *
         * No se comprueba el nombre del servidor (hostname): la IP del PC puede cambiar y su
         * certificado no la lleva. Es seguro porque la huella ya identifica al PC exacto.
         */
        @SuppressLint("BadHostnameVerifier")
        fun pin(builder: OkHttpClient.Builder, expectedFingerprint: () -> String?): OkHttpClient.Builder {
            val trustManager = PinnedTrustManager(expectedFingerprint)
            val sslContext = SSLContext.getInstance("TLS").apply { init(null, arrayOf(trustManager), null) }
            return builder
                .sslSocketFactory(sslContext.socketFactory, trustManager)
                .hostnameVerifier { _, _ -> true }
        }
    }
}
