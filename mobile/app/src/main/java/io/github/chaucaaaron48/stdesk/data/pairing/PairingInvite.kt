package io.github.chaucaaaron48.stdesk.data.pairing

import java.net.URI
import java.net.URISyntaxException
import java.net.URLDecoder

/**
 * Lo que trae el QR del PC: dónde está y cómo demostrar que es él.
 *
 * Formato (ver protocol/PROTOCOL.md):
 * `stdesk://pair?v=1&h=192.168.1.20,10.0.0.5&p=8765&c=CÓDIGO&fp=HUELLA`
 *
 * @property hosts IPs del PC en la red local; se prueban en orden.
 * @property code código de un solo uso que el PC cambia por un token.
 * @property fingerprint huella SHA-256 del certificado del PC (Base64 URL).
 */
data class PairingInvite(
    val hosts: List<String>,
    val port: Int,
    val code: String,
    val fingerprint: String,
) {
    companion object {
        const val SCHEME = "stdesk"
        const val SUPPORTED_VERSION = "1"

        /** SHA-256 = 32 bytes = 43 caracteres en Base64 URL sin relleno. */
        private const val FINGERPRINT_LENGTH = 43

        private val base64Url = Regex("^[A-Za-z0-9_-]+$")
        private val host = Regex("^[A-Za-z0-9.-]{1,253}$")

        /**
         * Lee el enlace del QR. null si no es un enlace de STDesk o le falta algo: un QR
         * cualquiera (una web, un wifi) no debe confundirse con uno del PC.
         */
        fun parse(link: String): PairingInvite? {
            val uri = try {
                URI(link.trim())
            } catch (_: URISyntaxException) {
                return null
            }
            if (!uri.scheme.equals(SCHEME, ignoreCase = true) || uri.host != "pair") return null

            val query = parseQuery(uri.rawQuery ?: return null)
            if (query["v"] != SUPPORTED_VERSION) return null

            val hosts = query["h"].orEmpty().split(',').map { it.trim() }.filter { it.isNotEmpty() }
            val port = query["p"]?.toIntOrNull()
            val code = query["c"].orEmpty()
            val fingerprint = query["fp"].orEmpty()

            val isValid = hosts.isNotEmpty() && hosts.all { host.matches(it) } &&
                port != null && port in 1..65_535 &&
                base64Url.matches(code) &&
                fingerprint.length == FINGERPRINT_LENGTH && base64Url.matches(fingerprint)

            return if (isValid) PairingInvite(hosts, port, code, fingerprint) else null
        }

        private fun parseQuery(rawQuery: String): Map<String, String> =
            rawQuery.split('&')
                .mapNotNull { pair ->
                    val separator = pair.indexOf('=')
                    if (separator <= 0) null else pair.substring(0, separator) to decode(pair.substring(separator + 1))
                }
                .toMap()

        // La versión con Charset es de Android 13; la de String existe en todas.
        private fun decode(value: String): String = URLDecoder.decode(value, "UTF-8")
    }
}
