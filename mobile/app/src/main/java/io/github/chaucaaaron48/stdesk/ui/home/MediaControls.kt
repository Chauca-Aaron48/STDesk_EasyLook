package io.github.chaucaaaron48.stdesk.ui.home

import androidx.compose.animation.core.animateFloatAsState
import androidx.compose.foundation.Canvas
import androidx.compose.foundation.background
import androidx.compose.foundation.clickable
import androidx.compose.foundation.interaction.MutableInteractionSource
import androidx.compose.foundation.interaction.collectIsPressedAsState
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.shape.CircleShape
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.rounded.SkipNext
import androidx.compose.material.icons.rounded.SkipPrevious
import androidx.compose.material3.Icon
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Text
import androidx.compose.material3.ripple
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.remember
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.alpha
import androidx.compose.ui.draw.clip
import androidx.compose.ui.geometry.Offset
import androidx.compose.ui.graphics.Path
import androidx.compose.ui.graphics.StrokeJoin
import androidx.compose.ui.graphics.drawscope.Stroke
import androidx.compose.ui.graphics.graphicsLayer
import androidx.compose.ui.graphics.vector.ImageVector
import androidx.compose.ui.hapticfeedback.HapticFeedbackType
import androidx.compose.ui.platform.LocalHapticFeedback
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.semantics.Role
import androidx.compose.ui.semantics.contentDescription
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.unit.Dp
import androidx.compose.ui.unit.dp
import androidx.compose.ui.util.lerp
import io.github.chaucaaaron48.stdesk.R
import io.github.chaucaaaron48.stdesk.ui.common.glass
import io.github.chaucaaaron48.stdesk.ui.theme.StDeskColors
import io.github.chaucaaaron48.stdesk.ui.theme.StDeskMotion

/**
 * Anterior, reproducir/pausar y siguiente, con los iconos redondeados de Material, dentro
 * de una cápsula de cristal que los agrupa (al estilo del Liquid Glass de Apple).
 * Reproducir/pausar es más grande porque es el control principal.
 * El cristal está simulado (ver [glass]).
 */
@Composable
fun MediaControls(
    isPlaying: Boolean,
    enabled: Boolean,
    onPrevious: () -> Unit,
    onPlayPause: () -> Unit,
    onNext: () -> Unit,
    modifier: Modifier = Modifier,
    size: MediaControlsSize = MediaControlsSize.Card,
) {
    Row(
        horizontalArrangement = Arrangement.spacedBy(size.gap),
        verticalAlignment = Alignment.CenterVertically,
        modifier = modifier
            .alpha(if (enabled) 1f else DISABLED_ALPHA)
            .clip(CircleShape)
            .glass(CircleShape)
            .padding(horizontal = size.capsulePadding, vertical = CAPSULE_VERTICAL_PADDING),
    ) {
        ControlButton(stringResource(R.string.media_previous), size.secondary, enabled, onPrevious) {
            ControlIcon(Icons.Rounded.SkipPrevious)
        }
        ControlButton(
            description = stringResource(if (isPlaying) R.string.media_pause else R.string.media_play),
            size = size.primary,
            enabled = enabled,
            onClick = onPlayPause,
        ) {
            PlayPauseIcon(isPlaying)
        }
        ControlButton(stringResource(R.string.media_next), size.secondary, enabled, onNext) {
            ControlIcon(Icons.Rounded.SkipNext)
        }
    }
}

/**
 * Botón redondo sin fondo que encoge un poco mientras se pulsa y rebota al soltarlo. El
 * icono ocupa todo el botón: los iconos de Material ya dejan margen alrededor del dibujo,
 * así que el área táctil coincide con el botón.
 */
@Composable
private fun ControlButton(
    description: String,
    size: Dp,
    enabled: Boolean,
    onClick: () -> Unit,
    icon: @Composable () -> Unit,
) {
    val haptics = LocalHapticFeedback.current
    val interactionSource = remember { MutableInteractionSource() }
    val isPressed by interactionSource.collectIsPressedAsState()
    val scale by animateFloatAsState(
        targetValue = if (isPressed) PRESSED_SCALE else 1f,
        animationSpec = StDeskMotion.fastSpatial(),
        label = "pulsación",
    )

    Box(
        contentAlignment = Alignment.Center,
        modifier = Modifier
            .size(size)
            // graphicsLayer: la escala se aplica al dibujar, sin recolocar los botones vecinos.
            .graphicsLayer {
                scaleX = scale
                scaleY = scale
            }
            .clip(CircleShape)
            .clickable(interactionSource = interactionSource, indication = ripple(), enabled = enabled, role = Role.Button) {
                haptics.performHapticFeedback(HapticFeedbackType.LongPress)
                onClick()
            }
            .semantics { contentDescription = description },
    ) {
        icon()
    }
}

/** Icono de un control. La descripción la lleva el botón. */
@Composable
private fun ControlIcon(icon: ImageVector) {
    Icon(imageVector = icon, contentDescription = null, tint = StDeskColors.Control, modifier = Modifier.fillMaxSize())
}

/**
 * Icono de reproducir que se transforma en pausa (y al revés).
 *
 * El triángulo de "play" se dibuja como dos piezas de 4 esquinas: su mitad izquierda y su
 * mitad derecha. Cada pieza se deforma hasta una de las barras de "pausa", moviendo cada
 * esquina en línea recta desde su posición en un icono hasta la del otro.
 */
@Composable
private fun PlayPauseIcon(isPlaying: Boolean) {
    // 0 = play, 1 = pausa. Con rebote: el icono "se pasa" un poco y vuelve.
    val progress by animateFloatAsState(
        targetValue = if (isPlaying) 1f else 0f,
        animationSpec = StDeskMotion.fastSpatial(),
        label = "playPausa",
    )
    val path = remember { Path() }

    Canvas(modifier = Modifier.fillMaxSize()) {
        // Las coordenadas están en la cuadrícula de 24 × 24 de los iconos de Material.
        val unit = size.minDimension / ICON_GRID
        path.reset()
        path.addMorphedQuad(PLAY_LEFT, PAUSE_LEFT, progress, unit)
        path.addMorphedQuad(PLAY_RIGHT, PAUSE_RIGHT, progress, unit)

        drawPath(path, StDeskColors.Control)
        // Un trazo con uniones redondas encima redondea las esquinas, como en los iconos
        // "Rounded" de Material (por eso las piezas están 1 unidad hacia dentro).
        drawPath(path, StDeskColors.Control, style = Stroke(width = CORNER_RADIUS * 2 * unit, join = StrokeJoin.Round))
    }
}

/** Añade al camino la pieza intermedia entre [from] y [to] (4 esquinas cada una). */
private fun Path.addMorphedQuad(from: List<Offset>, to: List<Offset>, fraction: Float, unit: Float) {
    from.indices.forEach { index ->
        val x = lerp(from[index].x, to[index].x, fraction) * unit
        val y = lerp(from[index].y, to[index].y, fraction) * unit
        if (index == 0) moveTo(x, y) else lineTo(x, y)
    }
    close()
}

/** Mensaje centrado (p. ej. "No suena nada en el PC"). */
@Composable
fun HomeMessage(text: String, modifier: Modifier = Modifier) {
    Text(text = text, style = MaterialTheme.typography.titleLarge, color = StDeskColors.TextSecondary, modifier = modifier)
}

/**
 * Medidas de los controles: reproducir/pausar ([primary]), anterior y siguiente
 * ([secondary]), el hueco entre botones ([gap]) y el margen de la cápsula a los lados
 * ([capsulePadding]). El dibujo de cada icono ocupa la mitad central de su botón; el resto
 * es margen que también se puede tocar.
 */
enum class MediaControlsSize(val primary: Dp, val secondary: Dp, val gap: Dp, val capsulePadding: Dp) {
    /** Tarjeta del carrusel y reproductor: cápsula de 256 × 80 dp. */
    Card(primary = 72.dp, secondary = 56.dp, gap = 20.dp, capsulePadding = 16.dp),

    /** Tarjeta ampliada: cápsula de 320 × 96 dp, casi el ancho de la barra de volumen (340). */
    Large(primary = 88.dp, secondary = 68.dp, gap = 28.dp, capsulePadding = 20.dp),
}

/** Margen de la cápsula arriba y abajo del botón de reproducir. */
private val CAPSULE_VERTICAL_PADDING = 4.dp

private const val DISABLED_ALPHA = 0.4f

/** Escala de un botón mientras se pulsa. */
private const val PRESSED_SCALE = 0.85f

// ── Geometría de play/pausa (cuadrícula de 24 × 24, esquinas en sentido horario) ──

private const val ICON_GRID = 24f
private const val CORNER_RADIUS = 1f

/*
 * Triángulo de play: de x = 8.25 a 16.75, con el centro de su caja en 12.5. El centro
 * exacto (12) lo haría parecer corrido a la izquierda, porque casi todo su peso está en el
 * lado recto; antes estaba en 13.25 y quedaba más hueco a su izquierda que a su derecha
 * entre los botones. Medio punto a la derecha es la corrección óptica habitual.
 */

/** Mitad izquierda del triángulo de play. */
private val PLAY_LEFT = listOf(Offset(8.25f, 6.5f), Offset(12.5f, 9.25f), Offset(12.5f, 14.75f), Offset(8.25f, 17.5f))

/** Mitad derecha: un triángulo, con la punta repetida para tener también 4 esquinas. */
private val PLAY_RIGHT = listOf(Offset(12.5f, 9.25f), Offset(16.75f, 12f), Offset(16.75f, 12f), Offset(12.5f, 14.75f))

private val PAUSE_LEFT = listOf(Offset(7f, 6f), Offset(9f, 6f), Offset(9f, 18f), Offset(7f, 18f))
private val PAUSE_RIGHT = listOf(Offset(15f, 6f), Offset(17f, 6f), Offset(17f, 18f), Offset(15f, 18f))
