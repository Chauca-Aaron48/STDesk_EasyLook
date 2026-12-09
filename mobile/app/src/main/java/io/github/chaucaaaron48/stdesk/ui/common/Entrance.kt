package io.github.chaucaaaron48.stdesk.ui.common

import androidx.compose.animation.core.FastOutSlowInEasing
import androidx.compose.ui.Modifier
import androidx.compose.ui.graphics.graphicsLayer
import androidx.compose.ui.unit.dp

/** Lo que tarda en aparecer cada elemento. */
const val ENTRANCE_ITEM_MILLIS = 420

/** Retraso entre un elemento y el siguiente. */
const val ENTRANCE_STAGGER_MILLIS = 55

/** Tras este número de elementos ya no se añade más retraso (no hacer esperar de más). */
private const val MAX_STAGGERED_ITEMS = 8

/** Duración total de la entrada: lo que tarda el último elemento en terminar. */
const val ENTRANCE_TOTAL_MILLIS = ENTRANCE_ITEM_MILLIS + ENTRANCE_STAGGER_MILLIS * MAX_STAGGERED_ITEMS

/**
 * Entrada escalonada: el elemento número [index] aparece (sube un poco, crece y se hace
 * visible) un instante después que el anterior, en lugar de todos a la vez.
 *
 * @param elapsedMillis milisegundos desde que empezó la entrada. Es una función para que
 * se lea al dibujar (dentro de graphicsLayer) y la animación no recomponga la pantalla.
 */
fun Modifier.staggeredEntrance(index: Int, elapsedMillis: () -> Float): Modifier = graphicsLayer {
    val start = index.coerceAtMost(MAX_STAGGERED_ITEMS) * ENTRANCE_STAGGER_MILLIS
    val linear = ((elapsedMillis() - start) / ENTRANCE_ITEM_MILLIS).coerceIn(0f, 1f)
    val progress = FastOutSlowInEasing.transform(linear)

    alpha = progress
    translationY = (1f - progress) * ENTRANCE_OFFSET.toPx()
    val scale = ENTRANCE_START_SCALE + (1f - ENTRANCE_START_SCALE) * progress
    scaleX = scale
    scaleY = scale
}

private val ENTRANCE_OFFSET = 28.dp
private const val ENTRANCE_START_SCALE = 0.92f
