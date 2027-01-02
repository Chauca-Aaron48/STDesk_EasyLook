package io.github.chaucaaaron48.stdesk.data.connection

import io.github.chaucaaaron48.stdesk.data.pairing.FingerprintMismatchException
import io.github.chaucaaaron48.stdesk.data.pairing.hasCause
import io.github.chaucaaaron48.stdesk.data.protocol.ClientMessage
import io.github.chaucaaaron48.stdesk.data.protocol.ProtocolCodec
import io.github.chaucaaaron48.stdesk.data.protocol.ServerMessage
import io.github.chaucaaaron48.stdesk.di.ApplicationScope
import javax.inject.Inject
import javax.inject.Singleton
import kotlin.coroutines.resume
import kotlinx.coroutines.CoroutineScope
import kotlinx.coroutines.Job
import kotlinx.coroutines.delay
import kotlinx.coroutines.flow.MutableSharedFlow
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.SharedFlow
import kotlinx.coroutines.flow.StateFlow
import kotlinx.coroutines.flow.asSharedFlow
import kotlinx.coroutines.flow.asStateFlow
import kotlinx.coroutines.launch
import kotlinx.coroutines.suspendCancellableCoroutine
import okhttp3.OkHttpClient
import okhttp3.Request
import okhttp3.Response
import okhttp3.WebSocket
import okhttp3.WebSocketListener

/**
 * Adaptador: implementa [DeckConnection] con el WebSocket de OkHttp.
 *
 * Funcionamiento: [connect] lanza un bucle en segundo plano que abre el socket,
 * espera a que se cierre y, si se cierra, espera según [reconnectPolicy] y vuelve a
 * abrirlo. [disconnect] cancela ese bucle (y con él, el socket).
 *
 * `@Inject constructor`: Hilt sabe crear esta clase pasándole sus dependencias
 * (como `services.AddSingleton<...>()` + inyección por constructor en C#).
 */
@Singleton
class OkHttpDeckConnection @Inject constructor(
    private val client: OkHttpClient,
    @param:ApplicationScope private val scope: CoroutineScope,
    private val reconnectPolicy: ReconnectPolicy,
) : DeckConnection {

    // Patrón habitual en Kotlin: la versión mutable es privada (_state) y hacia
    // fuera se expone solo de lectura, para que nadie más pueda modificarla.
    private val _state = MutableStateFlow<ConnectionState>(ConnectionState.Disconnected())
    override val state: StateFlow<ConnectionState> = _state.asStateFlow()

    // Buffer de 64 mensajes: OkHttp entrega los mensajes en su propio hilo y no se
    // le puede bloquear esperando a que la app los procese.
    private val _messages = MutableSharedFlow<ServerMessage>(extraBufferCapacity = 64)
    override val messages: SharedFlow<ServerMessage> = _messages.asSharedFlow()

    private var connectionJob: Job? = null

    // @Volatile: se escribe desde un hilo y se lee desde otros; garantiza que
    // todos vean el valor más reciente (como std::atomic en C++ para un puntero).
    @Volatile
    private var openSocket: WebSocket? = null

    // @Synchronized: un solo hilo a la vez dentro del método (como un std::mutex).
    @Synchronized
    override fun connect(url: String) {
        stopConnectionLoop()

        val request = try {
            Request.Builder().url(url).build()
        } catch (_: IllegalArgumentException) {
            _state.value = ConnectionState.Disconnected(error = "Dirección no válida: $url")
            return
        }

        connectionJob = scope.launch { runConnectionLoop(url, request) }
    }

    @Synchronized
    override fun disconnect() {
        stopConnectionLoop()
        _state.value = ConnectionState.Disconnected()
    }

    override fun send(message: ClientMessage): Boolean {
        // Si no hay socket abierto, `?.` corta la cadena y devuelve null → false.
        return openSocket?.send(ProtocolCodec.encode(message)) ?: false
    }

    private fun stopConnectionLoop() {
        connectionJob?.cancel() // cierra el socket (ver invokeOnCancellation)
        connectionJob = null
        openSocket = null
    }

    /** Abre el socket una y otra vez hasta que se cancele el bucle. */
    private suspend fun runConnectionLoop(url: String, request: Request) {
        var attempt = 1
        while (true) {
            _state.value = ConnectionState.Connecting(url, attempt)

            val outcome = openAndAwaitClose(url, request)
            openSocket = null

            // Reintentar no arreglaría esto (el PC olvidó este móvil o no es el PC emparejado):
            // se para y la pantalla de conexión explica qué hacer.
            if (outcome.fatalError != null) {
                _state.value = ConnectionState.Disconnected(error = outcome.fatalError)
                return
            }

            // Si llegó a conectarse, la siguiente espera vuelve a ser la mínima.
            if (outcome.wasConnected) attempt = 1

            val waitMillis = reconnectPolicy.delayFor(attempt)
            _state.value = ConnectionState.WaitingToRetry(url, attempt, waitMillis, outcome.reason)
            delay(waitMillis) // si se llama a disconnect() aquí, el bucle termina
            attempt++
        }
    }

    /**
     * Resultado de una conexión, cuando ya se ha cerrado.
     * [fatalError]: motivo para dejar de reintentar; null si merece la pena volver a probar.
     */
    private data class SocketOutcome(val wasConnected: Boolean, val reason: String?, val fatalError: String? = null)

    /**
     * Abre un socket y suspende (sin bloquear el hilo) hasta que se cierra o falla.
     *
     * `suspendCancellableCoroutine` convierte la API de callbacks de OkHttp en una
     * función que se puede esperar, igual que un TaskCompletionSource en C#.
     */
    private suspend fun openAndAwaitClose(url: String, request: Request): SocketOutcome =
        suspendCancellableCoroutine { continuation ->
            var wasConnected = false

            val listener = object : WebSocketListener() {
                override fun onOpen(webSocket: WebSocket, response: Response) {
                    // Si la conexión se canceló mientras se abría, se ignora: si no,
                    // un socket viejo podría marcar como "conectado" a uno nuevo.
                    if (!continuation.isActive) return
                    wasConnected = true
                    openSocket = webSocket
                    _state.value = ConnectionState.Connected(url)
                }

                override fun onMessage(webSocket: WebSocket, text: String) {
                    if (!continuation.isActive) return
                    // Un mensaje inválido se descarta sin cerrar la conexión.
                    ProtocolCodec.decode(text)?.let { message -> _messages.tryEmit(message) }
                }

                override fun onClosing(webSocket: WebSocket, code: Int, reason: String) {
                    // El PC pide cerrar: se responde para completar el cierre.
                    webSocket.close(NORMAL_CLOSURE, null)
                }

                override fun onClosed(webSocket: WebSocket, code: Int, reason: String) {
                    if (continuation.isActive) {
                        continuation.resume(SocketOutcome(wasConnected, reason.ifEmpty { "Conexión cerrada" }))
                    }
                }

                override fun onFailure(webSocket: WebSocket, t: Throwable, response: Response?) {
                    if (continuation.isActive) {
                        continuation.resume(
                            SocketOutcome(wasConnected, t.message ?: t.javaClass.simpleName, fatalErrorOf(t, response)),
                        )
                    }
                }
            }

            val socket = client.newWebSocket(request, listener)

            // Se ejecuta al llamar a disconnect(): cierra el socket de forma ordenada.
            continuation.invokeOnCancellation {
                socket.close(NORMAL_CLOSURE, "Client disconnected")
            }
        }

    private companion object {
        /** Código WebSocket de cierre normal (RFC 6455). */
        const val NORMAL_CLOSURE = 1000

        const val HTTP_UNAUTHORIZED = 401

        fun fatalErrorOf(error: Throwable, response: Response?): String? = when {
            response?.code == HTTP_UNAUTHORIZED ->
                "El PC ya no reconoce este móvil: puede que le hayan quitado el acceso. Vuelve a escanear el QR."
            error.hasCause<FingerprintMismatchException>() ->
                "El certificado del PC no coincide con el emparejado. Vuelve a escanear el QR."
            else -> null
        }
    }
}
