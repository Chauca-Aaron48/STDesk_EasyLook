package io.github.chaucaaaron48.stdesk.data.pairing

import java.io.IOException
import javax.inject.Inject
import javax.inject.Singleton
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.withContext
import kotlinx.serialization.Serializable
import kotlinx.serialization.SerializationException
import kotlinx.serialization.json.Json
import okhttp3.MediaType.Companion.toMediaType
import okhttp3.OkHttpClient
import okhttp3.Request
import okhttp3.RequestBody.Companion.toRequestBody

/** Emparejar falló; [message] está pensado para enseñarlo tal cual. */
class PairingException(message: String) : Exception(message)

/** Puerto: cambia el código del QR por un token del PC. */
fun interface PairingClient {
    /** Empareja con el PC de [invite]. Lanza [PairingException] si no lo consigue. */
    suspend fun pair(invite: PairingInvite, deviceName: String): PairedServer
}

/**
 * Adaptador: `POST https://IP:puerto/pair` con el código, probando cada IP del QR hasta que una
 * responde. La conexión ya va cifrada y con la huella del QR: el código nunca viaja en claro ni
 * llega a otro equipo.
 */
@Singleton
class OkHttpPairingClient @Inject constructor(
    private val client: OkHttpClient,
) : PairingClient {

    @Serializable
    private data class PairRequest(val code: String, val deviceName: String)

    @Serializable
    private data class PairResponse(val deviceId: String, val token: String)

    private val json = Json { ignoreUnknownKeys = true }

    override suspend fun pair(invite: PairingInvite, deviceName: String): PairedServer =
        withContext(Dispatchers.IO) {
            val pairingClient = pairingHttpClient(client, invite.fingerprint)
            val body = json.encodeToString(PairRequest.serializer(), PairRequest(invite.code, deviceName))
                .toRequestBody(JSON_MEDIA_TYPE)

            for (host in invite.hosts) {
                val address = "$host:${invite.port}"
                val request = Request.Builder().url("https://$address$PAIR_PATH").post(body).build()
                val response = try {
                    pairingClient.newCall(request).execute()
                } catch (exception: IOException) {
                    // Si el certificado no coincide, no es el PC del QR: no se prueba nada más con él.
                    if (exception.hasCause<FingerprintMismatchException>()) {
                        throw PairingException("El PC no coincide con el del QR. Vuelve a escanearlo.")
                    }
                    continue // esa IP no responde: se prueba la siguiente
                }

                response.use {
                    when {
                        it.isSuccessful -> {
                            val token = try {
                                json.decodeFromString(PairResponse.serializer(), it.body.string()).token
                            } catch (_: SerializationException) {
                                throw PairingException("El PC respondió algo inesperado.")
                            }
                            return@withContext PairedServer(address, invite.fingerprint, token)
                        }

                        it.code == HTTP_FORBIDDEN -> throw PairingException(
                            "El código caducó o ya se usó. Escanea el QR más reciente de la consola.",
                        )

                        else -> throw PairingException("El PC rechazó el emparejamiento (error ${it.code}).")
                    }
                }
            }

            throw PairingException("No se encontró el PC. Comprueba que el servidor está abierto y en la misma Wi-Fi.")
        }

    companion object {
        /**
         * Cliente propio para emparejar: la huella es la del QR, no la del PC guardado, y sin
         * interceptores. El cliente general lleva [AuthInterceptor], y si el QR nuevo apunta a la
         * misma IP y puerto que el PC guardado, enviaría el token anterior a otro equipo.
         */
        internal fun pairingHttpClient(base: OkHttpClient, fingerprint: String): OkHttpClient {
            val builder = base.newBuilder().apply {
                interceptors().clear()
                networkInterceptors().clear()
            }
            return PinnedTrustManager.pin(builder) { fingerprint }.build()
        }

        private const val PAIR_PATH = "/pair"
        private const val HTTP_FORBIDDEN = 403
        private val JSON_MEDIA_TYPE = "application/json".toMediaType()
    }
}

/** true si [T] está en la cadena de causas (OkHttp envuelve los fallos del certificado). */
inline fun <reified T : Throwable> Throwable.hasCause(): Boolean =
    generateSequence(this) { it.cause }.any { it is T }
