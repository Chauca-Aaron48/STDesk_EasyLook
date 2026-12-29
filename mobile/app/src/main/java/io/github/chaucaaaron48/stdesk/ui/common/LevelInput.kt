package io.github.chaucaaaron48.stdesk.ui.common

import androidx.compose.foundation.gestures.Orientation
import androidx.compose.foundation.gestures.detectHorizontalDragGestures
import androidx.compose.foundation.gestures.detectTapGestures
import androidx.compose.foundation.gestures.detectVerticalDragGestures
import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.State
import androidx.compose.runtime.Stable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.rememberUpdatedState
import androidx.compose.runtime.setValue
import androidx.compose.ui.Modifier
import androidx.compose.ui.geometry.Offset
import androidx.compose.ui.input.pointer.pointerInput
import androidx.compose.ui.unit.IntSize
import kotlinx.coroutines.delay

/** Nivel máximo de una barra (volumen de 0 a 100). */
const val MAX_LEVEL = 100

/** Cuánto se espera a que el PC confirme el nivel antes de volver a mostrar el suyo. */
private const val CONFIRMATION_TIMEOUT_MILLIS = 1_500L

/**
 * Estado de una barra que el usuario arrastra (volumen) mientras el PC informa del
 * valor real.
 *
 * Mientras el dedo se mueve se muestra el nivel "local"; si se mostrara el del PC, la
 * barra saltaría hacia atrás con cada estado que llega con retraso respecto al dedo.
 *
 * @Stable: le indica a Compose que los cambios de esta clase se notifican mediante
 * estados observables, así puede saltarse redibujados innecesarios.
 */
@Stable
class LevelInput internal constructor(private val onLevelChange: State<(Int) -> Unit>) {

    /** Nivel elegido por el usuario aún no confirmado por el PC; null = se muestra el del PC. */
    var localLevel by mutableStateOf<Int?>(null)
        internal set

    var isDragging by mutableStateOf(false)
        private set

    /** Nivel a dibujar: el del dedo si lo hay; si no, el del PC. */
    fun displayedLevel(serverLevel: Int?): Int = localLevel ?: serverLevel ?: 0

    /** Fija un nivel. Solo avisa (envía al PC) si cambia, para no repetir mensajes. */
    fun set(level: Int) {
        if (level != localLevel) {
            localLevel = level
            onLevelChange.value(level)
        }
    }

    fun startDrag(level: Int) {
        isDragging = true
        set(level)
    }

    fun endDrag() {
        isDragging = false
    }
}

/**
 * Crea y recuerda un [LevelInput].
 *
 * Al soltar, cuando el PC confirma el nivel (o pasado un tiempo), se vuelve a mostrar
 * el valor del PC. Así también se ve un cambio hecho desde el mezclador de Windows.
 */
@Composable
fun rememberLevelInput(serverLevel: Int?, onLevelChange: (Int) -> Unit): LevelInput {
    // rememberUpdatedState: el objeto se crea una sola vez, pero debe llamar siempre a la
    // versión más reciente de la función (como capturar por referencia en una lambda de C++).
    val currentOnLevelChange = rememberUpdatedState(onLevelChange)
    val input = remember { LevelInput(currentOnLevelChange) }

    LaunchedEffect(serverLevel, input.isDragging, input.localLevel) {
        if (!input.isDragging && input.localLevel != null) {
            if (serverLevel != input.localLevel) delay(CONFIRMATION_TIMEOUT_MILLIS)
            input.localLevel = null
        }
    }

    return input
}

/**
 * Gestos de una barra: tocar o arrastrar fija el nivel según la posición del dedo.
 *
 * @param orientation vertical (0 abajo, máximo arriba) u horizontal (0 izquierda, máximo derecha).
 * @param maxLevel nivel del extremo de la barra (100 en el volumen de Windows, 200 en Discord).
 */
fun Modifier.levelGestures(
    input: LevelInput,
    enabled: Boolean,
    orientation: Orientation,
    maxLevel: Int = MAX_LEVEL,
): Modifier {
    if (!enabled) return this

    fun levelAt(position: Offset, size: IntSize): Int {
        val fraction = when (orientation) {
            Orientation.Vertical -> 1f - position.y / size.height
            Orientation.Horizontal -> position.x / size.width
        }
        return (fraction * maxLevel).toInt().coerceIn(0, maxLevel)
    }

    // pointerInput(input, orientation): los gestos se recrean solo si cambian estas claves.
    return this
        .pointerInput(input, orientation, maxLevel) {
            detectTapGestures { offset -> input.set(levelAt(offset, size)) }
        }
        .pointerInput(input, orientation, maxLevel) {
            val onStart = { offset: Offset -> input.startDrag(levelAt(offset, size)) }
            val onEnd = { input.endDrag() }
            when (orientation) {
                Orientation.Vertical -> detectVerticalDragGestures(
                    onDragStart = onStart,
                    onDragEnd = onEnd,
                    onDragCancel = onEnd,
                    onVerticalDrag = { change, _ ->
                        change.consume()
                        input.set(levelAt(change.position, size))
                    },
                )

                Orientation.Horizontal -> detectHorizontalDragGestures(
                    onDragStart = onStart,
                    onDragEnd = onEnd,
                    onDragCancel = onEnd,
                    onHorizontalDrag = { change, _ ->
                        change.consume()
                        input.set(levelAt(change.position, size))
                    },
                )
            }
        }
}
