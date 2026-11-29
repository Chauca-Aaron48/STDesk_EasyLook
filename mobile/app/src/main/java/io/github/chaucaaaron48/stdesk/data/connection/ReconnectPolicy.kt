package io.github.chaucaaaron48.stdesk.data.connection

/**
 * Cuánto esperar antes de cada reintento: espera exponencial (1 s, 2 s, 4 s, 8 s...)
 * con un máximo.
 *
 * Así, si el PC está apagado, el teléfono no lo bombardea con intentos ni gasta
 * batería, pero cuando la caída es breve se reconecta enseguida.
 */
data class ReconnectPolicy(
    val initialDelayMillis: Long = 1_000,
    val maxDelayMillis: Long = 15_000,
) {
    /** Espera antes del intento número [attempt] + 1 (tras fallar el intento [attempt]). */
    fun delayFor(attempt: Int): Long {
        // `shl` = desplazamiento a la izquierda (<< en C++): multiplica por 2^n.
        // Se limita el exponente para que el número no se desborde.
        val exponent = (attempt - 1).coerceIn(0, 20)
        return (initialDelayMillis shl exponent).coerceAtMost(maxDelayMillis)
    }
}
