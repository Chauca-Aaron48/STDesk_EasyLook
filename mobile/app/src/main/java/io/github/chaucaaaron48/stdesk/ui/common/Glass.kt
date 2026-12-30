package io.github.chaucaaaron48.stdesk.ui.common

import androidx.compose.foundation.background
import androidx.compose.foundation.border
import androidx.compose.ui.Modifier
import androidx.compose.ui.geometry.Offset
import androidx.compose.ui.graphics.Brush
import androidx.compose.ui.graphics.Shape
import androidx.compose.ui.unit.dp
import io.github.chaucaaaron48.stdesk.ui.theme.StDeskColors

/**
 * Cristal al estilo del Liquid Glass de Apple, simulado con degradados: un relleno más claro
 * arriba y un borde que brilla arriba a la izquierda. No desenfoca lo de detrás (debajo
 * solo hay el color liso de la tarjeta, y desenfocarlo no cambiaría nada), así que cuesta
 * lo mismo que un fondo normal.
 */
fun Modifier.glass(shape: Shape): Modifier = this
    .background(GlassFill, shape)
    .border(GLASS_RIM_WIDTH, GlassRim, shape)

/** Relleno del cristal: más claro arriba, por donde le llega la luz. */
private val GlassFill = Brush.verticalGradient(listOf(StDeskColors.GlassFillTop, StDeskColors.GlassFillBottom))

/**
 * Borde del cristal, en diagonal: brilla arriba a la izquierda, casi desaparece en el
 * centro y vuelve a brillar un poco abajo a la derecha (el reflejo del lado opuesto).
 * Offset.Infinite: el degradado llega hasta la esquina inferior derecha, mida lo que mida.
 */
private val GlassRim = Brush.linearGradient(
    0f to StDeskColors.GlassRimLight,
    0.45f to StDeskColors.GlassRimFaint,
    1f to StDeskColors.GlassRimReflection,
    start = Offset.Zero,
    end = Offset.Infinite,
)

/** Grosor del borde del cristal. */
private val GLASS_RIM_WIDTH = 1.dp
