package io.github.chaucaaaron48.stdesk.data.connection

/**
 * Estado de la conexión con el PC. La UI lo observa para mostrar "Conectando...",
 * "Reintentando en 4 s", etc.
 *
 * Al ser `sealed`, un `when (state)` que no trate todos los casos no compila:
 * imposible olvidarse de uno al dibujar la pantalla.
 */
sealed interface ConnectionState {

    /** Sin conexión y sin intentar conectar. [error] explica por qué, si fue por un fallo. */
    data class Disconnected(val error: String? = null) : ConnectionState

    /** Abriendo el WebSocket. [attempt] empieza en 1 y crece con cada reintento. */
    data class Connecting(val url: String, val attempt: Int) : ConnectionState

    /** WebSocket abierto: ya se pueden enviar acciones. */
    data class Connected(val url: String) : ConnectionState

    /**
     * La conexión se cayó (o no se pudo abrir) y se volverá a intentar en [delayMillis] ms.
     * [reason] es el motivo del último fallo, si se conoce.
     */
    data class WaitingToRetry(
        val url: String,
        val attempt: Int,
        val delayMillis: Long,
        val reason: String?,
    ) : ConnectionState
}
