package io.github.chaucaaaron48.stdesk.data.video

import android.graphics.Bitmap
import android.graphics.BitmapFactory
import java.io.IOException
import javax.inject.Inject
import javax.inject.Singleton
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.channels.Channel
import kotlinx.coroutines.channels.awaitClose
import kotlinx.coroutines.flow.Flow
import kotlinx.coroutines.flow.buffer
import kotlinx.coroutines.flow.callbackFlow
import kotlinx.coroutines.flow.flowOn
import kotlinx.coroutines.flow.mapNotNull
import okhttp3.OkHttpClient
import okhttp3.Request
import okhttp3.Response
import okhttp3.WebSocket
import okhttp3.WebSocketListener
import okio.ByteString

/**
 * Recibe el vídeo que emite el PC en `/video/{id}`: cada mensaje binario del WebSocket
 * es un fotograma JPEG completo.
 *
 * Va por un WebSocket aparte del principal para que el vídeo, que pesa mucho, no retrase
 * los mensajes de estado.
 */
@Singleton
class VideoStreamClient @Inject constructor(private val client: OkHttpClient) {

    /**
     * Fotogramas de la fuente [sourceId] mientras se recoja el flujo. El flujo termina
     * cuando el PC cierra el vídeo (p. ej. se cerró la ventana) y falla con una
     * [IOException] si se corta la conexión. Al dejar de recogerlo, se cierra el socket.
     *
     * Si decodificar va más lento que lo que llega, se descartan los fotogramas
     * intermedios: siempre se muestra el más reciente.
     */
    fun frames(httpBaseUrl: String, sourceId: String): Flow<Bitmap> =
        callbackFlow {
            val request = Request.Builder().url(videoUrlOf(httpBaseUrl, sourceId)).build()
            val socket = client.newWebSocket(
                request,
                object : WebSocketListener() {
                    override fun onMessage(webSocket: WebSocket, bytes: ByteString) {
                        trySend(bytes.toByteArray())
                    }

                    override fun onClosing(webSocket: WebSocket, code: Int, reason: String) {
                        webSocket.close(NORMAL_CLOSURE, null)
                        channel.close()
                    }

                    override fun onClosed(webSocket: WebSocket, code: Int, reason: String) {
                        channel.close()
                    }

                    override fun onFailure(webSocket: WebSocket, t: Throwable, response: Response?) {
                        channel.close(IOException("Video stream failed", t))
                    }
                },
            )
            awaitClose { socket.cancel() }
        }
            // CONFLATED: si llega un JPEG nuevo antes de decodificar el anterior, se queda el nuevo.
            .buffer(Channel.CONFLATED)
            .mapNotNull { jpeg -> BitmapFactory.decodeByteArray(jpeg, 0, jpeg.size) }
            .flowOn(Dispatchers.Default)

    companion object {
        private const val NORMAL_CLOSURE = 1000

        /**
         * "https://192.168.1.20:8765" + "pip" → "wss://192.168.1.20:8765/video/pip".
         * Sin `https://` se rechaza con [IllegalArgumentException]: el vídeo solo va cifrado.
         */
        fun videoUrlOf(httpBaseUrl: String, sourceId: String): String {
            require(httpBaseUrl.startsWith("https://")) { "Solo se admiten conexiones cifradas (https://): $httpBaseUrl" }
            val base = "wss://" + httpBaseUrl.removePrefix("https://")
            return "${base.trimEnd('/')}/video/$sourceId"
        }
    }
}
