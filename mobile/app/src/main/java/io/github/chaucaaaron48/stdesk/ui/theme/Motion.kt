package io.github.chaucaaaron48.stdesk.ui.theme

import androidx.compose.animation.core.FiniteAnimationSpec
import androidx.compose.animation.core.spring

/**
 * Movimiento de la app: los resortes (springs) del esquema "Expressive" de Material 3.
 *
 * Un resorte no tiene duración fija: tiene inercia y, si se interrumpe a mitad (p. ej. se
 * pulsa otra vez), continúa desde donde estaba en lugar de reiniciarse. Por eso se siente
 * más natural que una curva de tiempo fijo.
 *
 * - spatial (posición, tamaño, escala, forma): con un pequeño rebote.
 * - effects (opacidad, color, desenfoque): sin rebote, porque ahí rebotar se ve raro.
 *
 * Material 3 trae estos valores como MotionScheme.expressive(), pero en la versión estable
 * que usa la app todavía no es público; se copian aquí los mismos.
 */
object StDeskMotion {
    fun <T> fastSpatial(): FiniteAnimationSpec<T> = spring(dampingRatio = 0.6f, stiffness = 800f)
    fun <T> spatial(): FiniteAnimationSpec<T> = spring(dampingRatio = 0.8f, stiffness = 380f)
    fun <T> slowSpatial(): FiniteAnimationSpec<T> = spring(dampingRatio = 0.8f, stiffness = 200f)

    fun <T> fastEffects(): FiniteAnimationSpec<T> = spring(dampingRatio = 1f, stiffness = 3800f)
    fun <T> effects(): FiniteAnimationSpec<T> = spring(dampingRatio = 1f, stiffness = 1600f)
    fun <T> slowEffects(): FiniteAnimationSpec<T> = spring(dampingRatio = 1f, stiffness = 800f)
}
