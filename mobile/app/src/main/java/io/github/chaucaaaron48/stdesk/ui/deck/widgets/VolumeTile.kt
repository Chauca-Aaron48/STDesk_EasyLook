package io.github.chaucaaaron48.stdesk.ui.deck.widgets

import androidx.compose.foundation.background
import androidx.compose.foundation.gestures.detectTapGestures
import androidx.compose.foundation.gestures.detectVerticalDragGestures
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.fillMaxHeight
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.automirrored.filled.VolumeOff
import androidx.compose.material.icons.automirrored.filled.VolumeUp
import androidx.compose.material3.Icon
import androidx.compose.material3.IconButton
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Surface
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.rememberUpdatedState
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.alpha
import androidx.compose.ui.draw.clip
import androidx.compose.ui.draw.drawWithContent
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.graphics.drawscope.clipRect
import androidx.compose.ui.hapticfeedback.HapticFeedbackType
import androidx.compose.ui.input.pointer.pointerInput
import androidx.compose.ui.platform.LocalHapticFeedback
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.semantics.ProgressBarRangeInfo
import androidx.compose.ui.semantics.contentDescription
import androidx.compose.ui.semantics.progressBarRangeInfo
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.text.style.TextOverflow
import androidx.compose.ui.tooling.preview.Preview
import androidx.compose.ui.unit.dp
import io.github.chaucaaaron48.stdesk.R
import io.github.chaucaaaron48.stdesk.data.protocol.AudioSession
import io.github.chaucaaaron48.stdesk.ui.theme.STDeskTheme
import kotlinx.coroutines.delay

/**
 * Barra vertical con el volumen de una app, como una barra del mezclador de Windows.
 *
 * Se arrastra (o se toca) para fijar el nivel; el altavoz de abajo silencia la app.
 *
 * @param session volumen actual de la app; null si no tiene audio (no está abierta).
 * @param onLevelChange se llama al cambiar el nivel (0–100), solo cuando cambia de valor.
 */
@Composable
fun VolumeTile(
    sourceLabel: String,
    session: AudioSession?,
    enabled: Boolean,
    onLevelChange: (Int) -> Unit,
    onToggleMute: () -> Unit,
    modifier: Modifier = Modifier,
) {
    val haptics = LocalHapticFeedback.current
    val isActive = enabled && session != null

    // Nivel "local" mientras el dedo mueve la barra. Sin él, la barra saltaría hacia atrás
    // con cada estado del PC que llega con retraso respecto al dedo.
    var localLevel by remember { mutableStateOf<Int?>(null) }
    var isDragging by remember { mutableStateOf(false) }

    // Al soltar: cuando el PC confirma el nivel (o pasado un tiempo), se vuelve a mostrar
    // el valor del PC. Así el cambio hecho desde el mezclador de Windows también se ve.
    LaunchedEffect(session?.level, isDragging, localLevel) {
        if (!isDragging && localLevel != null) {
            if (session?.level == localLevel) {
                localLevel = null
            } else {
                delay(CONFIRMATION_TIMEOUT_MILLIS)
                localLevel = null
            }
        }
    }

    val level = localLevel ?: session?.level ?: 0

    // rememberUpdatedState: los gestos se crean una sola vez, pero deben llamar siempre a
    // la versión más reciente de la función (como capturar por referencia en una lambda de C++).
    val currentOnLevelChange by rememberUpdatedState(onLevelChange)
    fun setLevel(newLevel: Int) {
        if (newLevel != localLevel) {
            localLevel = newLevel
            currentOnLevelChange(newLevel)
        }
    }

    Surface(
        shape = MaterialTheme.shapes.large,
        color = MaterialTheme.colorScheme.secondaryContainer,
        modifier = modifier
            .fillMaxSize()
            .alpha(if (isActive) 1f else DISABLED_ALPHA),
    ) {
        // Toda la tarjeta es la barra (como el control de volumen de un móvil): el nombre y el
        // número van dentro, para dejar al dedo la mayor superficie posible.
        Column(
            modifier = Modifier.padding(6.dp),
            verticalArrangement = Arrangement.spacedBy(2.dp),
            horizontalAlignment = Alignment.CenterHorizontally,
        ) {
            val description = stringResource(R.string.volume_description, sourceLabel)
            Box(
                contentAlignment = Alignment.BottomCenter,
                modifier = Modifier
                    .weight(1f)
                    .fillMaxWidth()
                    .clip(MaterialTheme.shapes.medium)
                    .background(MaterialTheme.colorScheme.surface)
                    .semantics {
                        contentDescription = description
                        progressBarRangeInfo = ProgressBarRangeInfo(level / MAX_LEVEL.toFloat(), 0f..1f)
                    }
                    // pointerInput(isActive): los gestos se reinician si cambia isActive.
                    .pointerInput(isActive) {
                        if (!isActive) return@pointerInput
                        detectTapGestures { offset -> setLevel(levelAt(offset.y, size.height)) }
                    }
                    .pointerInput(isActive) {
                        if (!isActive) return@pointerInput
                        detectVerticalDragGestures(
                            onDragStart = { offset ->
                                isDragging = true
                                setLevel(levelAt(offset.y, size.height))
                            },
                            onDragEnd = { isDragging = false },
                            onDragCancel = { isDragging = false },
                            onVerticalDrag = { change, _ ->
                                change.consume()
                                setLevel(levelAt(change.position.y, size.height))
                            },
                        )
                    },
            ) {
                val fraction = level / MAX_LEVEL.toFloat()

                // Parte rellena: crece desde abajo según el nivel.
                Box(
                    modifier = Modifier
                        .fillMaxWidth()
                        .fillMaxHeight(fraction)
                        .background(
                            if (session?.isMuted == true) {
                                MaterialTheme.colorScheme.outline
                            } else {
                                MaterialTheme.colorScheme.primary
                            },
                        ),
                )

                // Los textos se dibujan dos veces: oscuros sobre el fondo y claros recortados a la
                // zona rellena. Así se leen siempre, aunque el relleno los corte por la mitad.
                val levelText = if (session != null) "$level" else "—"
                BarLabels(sourceLabel, levelText, MaterialTheme.colorScheme.onSurface, Modifier.matchParentSize())
                BarLabels(
                    label = sourceLabel,
                    levelText = levelText,
                    color = MaterialTheme.colorScheme.onPrimary,
                    modifier = Modifier
                        .matchParentSize()
                        .drawWithContent {
                            // clipRect: solo pinta lo que cae dentro del rectángulo (la zona rellena).
                            clipRect(top = size.height * (1f - fraction)) { this@drawWithContent.drawContent() }
                        },
                )
            }

            IconButton(
                onClick = {
                    haptics.performHapticFeedback(HapticFeedbackType.LongPress)
                    onToggleMute()
                },
                enabled = isActive,
                modifier = Modifier.size(MUTE_BUTTON_SIZE),
            ) {
                val isMuted = session?.isMuted == true
                Icon(
                    imageVector = if (isMuted) Icons.AutoMirrored.Filled.VolumeOff else Icons.AutoMirrored.Filled.VolumeUp,
                    contentDescription = stringResource(if (isMuted) R.string.volume_unmute else R.string.volume_mute),
                )
            }
        }
    }
}

/** Nombre de la app y nivel, arriba y centrados dentro de la barra. */
@Composable
private fun BarLabels(label: String, levelText: String, color: Color, modifier: Modifier) {
    Column(
        horizontalAlignment = Alignment.CenterHorizontally,
        modifier = modifier.padding(horizontal = 4.dp, vertical = 8.dp),
    ) {
        Text(
            text = label,
            style = MaterialTheme.typography.labelMedium,
            color = color,
            maxLines = 1,
            overflow = TextOverflow.Ellipsis,
        )
        Text(text = levelText, style = MaterialTheme.typography.titleMedium, color = color)
    }
}

/** Nivel (0–100) que corresponde a una altura: y = 0 es arriba (100), y = [height] abajo (0). */
private fun levelAt(y: Float, height: Int): Int =
    ((1f - y / height) * MAX_LEVEL).toInt().coerceIn(0, MAX_LEVEL)

private const val MAX_LEVEL = 100
private val MUTE_BUTTON_SIZE = 36.dp
private const val DISABLED_ALPHA = 0.4f

/** Cuánto se espera a que el PC confirme el nivel antes de volver a mostrar el suyo. */
private const val CONFIRMATION_TIMEOUT_MILLIS = 1_500L

@Preview(widthDp = 100, heightDp = 220)
@Composable
private fun VolumeTilePreview() {
    STDeskTheme {
        VolumeTile(
            sourceLabel = "Spotify",
            session = AudioSession(app = "Spotify", level = 65, isMuted = false),
            enabled = true,
            onLevelChange = {},
            onToggleMute = {},
        )
    }
}
