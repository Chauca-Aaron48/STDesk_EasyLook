package io.github.chaucaaaron48.stdesk.ui.home

import androidx.compose.animation.animateColorAsState
import androidx.compose.animation.core.animateFloatAsState
import androidx.compose.animation.core.snap
import androidx.compose.foundation.background
import androidx.compose.foundation.border
import androidx.compose.foundation.clickable
import androidx.compose.foundation.gestures.Orientation
import androidx.compose.foundation.interaction.MutableInteractionSource
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxHeight
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.offset
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.layout.width
import androidx.compose.foundation.shape.CircleShape
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.automirrored.filled.VolumeOff
import androidx.compose.material.icons.automirrored.filled.VolumeUp
import androidx.compose.material3.Icon
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.remember
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.alpha
import androidx.compose.ui.draw.clip
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.graphics.lerp
import androidx.compose.ui.hapticfeedback.HapticFeedbackType
import androidx.compose.ui.platform.LocalHapticFeedback
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.semantics.ProgressBarRangeInfo
import androidx.compose.ui.semantics.Role
import androidx.compose.ui.semantics.contentDescription
import androidx.compose.ui.semantics.progressBarRangeInfo
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.tooling.preview.Preview
import androidx.compose.ui.unit.dp
import io.github.chaucaaaron48.stdesk.R
import io.github.chaucaaaron48.stdesk.data.protocol.AudioSession
import io.github.chaucaaaron48.stdesk.data.protocol.MediaSession
import io.github.chaucaaaron48.stdesk.ui.common.MAX_LEVEL
import io.github.chaucaaaron48.stdesk.ui.common.glass
import io.github.chaucaaaron48.stdesk.ui.common.levelGestures
import io.github.chaucaaaron48.stdesk.ui.common.rememberArtwork
import io.github.chaucaaaron48.stdesk.ui.common.rememberLevelInput
import io.github.chaucaaaron48.stdesk.ui.common.sharedCardModifiers
import io.github.chaucaaaron48.stdesk.ui.theme.STDeskTheme
import io.github.chaucaaaron48.stdesk.ui.theme.StDeskColors
import io.github.chaucaaaron48.stdesk.ui.theme.StDeskMotion
import io.github.chaucaaaron48.stdesk.ui.theme.StDeskType

/**
 * Tarjeta ampliada de una app: carátula grande, controles y volumen de la app.
 *
 * Ocupa toda la pantalla; tocar fuera de la tarjeta (o el gesto "atrás") la cierra.
 *
 * @param audio volumen de la app en el mezclador de Windows; null si no tiene sesión de audio.
 * @param onOpenPip abre el vídeo de la ventana flotante de esta app; null si no tiene
 * ninguna abierta (entonces no se muestra el botón).
 */
@Composable
fun MediaDetail(
    session: MediaSession,
    audio: AudioSession?,
    enabled: Boolean,
    onClose: () -> Unit,
    onPrevious: () -> Unit,
    onPlayPause: () -> Unit,
    onNext: () -> Unit,
    onVolumeChange: (Int) -> Unit,
    onToggleMute: () -> Unit,
    modifier: Modifier = Modifier,
    onOpenPip: (() -> Unit)? = null,
) {
    val artwork = rememberArtwork(session.artworkId)
    val artworkColor = artwork?.color?.let { Color(it) }
    val cardColor by artworkCardColor(session.appKey, artwork)
    val scrimColor by animateColorAsState(
        targetValue = artworkColor?.let { lerp(StDeskColors.PanelBackground, it, ARTWORK_TINT) }
            ?: StDeskColors.PanelBackground,
        animationSpec = StDeskMotion.slowEffects(),
        label = "velo",
    )

    // Fondo que cierra al tocarlo. Sin indicación (ripple): es el fondo, no un botón.
    Box(
        contentAlignment = Alignment.Center,
        modifier = modifier
            .fillMaxSize()
            .background(scrimColor.copy(alpha = SCRIM_ALPHA))
            .clickable(interactionSource = remember { MutableInteractionSource() }, indication = null, onClick = onClose),
    ) {
        val shared = sharedCardModifiers(session.appKey, CardShape)
        Box(
            modifier = Modifier
                .then(shared.card)
                .size(DETAIL_WIDTH, DETAIL_HEIGHT)
                .clip(CardShape)
                .background(cardColor)
                .border(1.dp, StDeskColors.CardBorder, CardShape)
                // Absorbe los toques dentro de la tarjeta para que no la cierren.
                .clickable(interactionSource = remember { MutableInteractionSource() }, indication = null) {},
        ) {
            Row(
                verticalAlignment = Alignment.CenterVertically,
                modifier = Modifier.padding(start = 20.dp, top = ARTWORK_TOP),
            ) {
                Artwork(artwork = artwork, size = ARTWORK_SIZE, modifier = shared.artwork)
                TrackInfo(
                    session = session,
                    titleStyle = StDeskType.DetailTitle,
                    artistStyle = StDeskType.DetailArtist,
                    modifier = Modifier
                        .padding(start = 14.dp)
                        .width(TEXT_WIDTH),
                )
            }

            AppLogo(
                appKey = session.appKey,
                appIconId = session.appIconId,
                modifier = Modifier.offset(x = 20.dp, y = 7.dp).then(shared.logo).size(LOGO_SIZE),
            )

            // Arriba a la derecha: imagen en imagen (como en el panel multimedia del navegador) y
            // cerrar, que siempre está para no depender de tocar fuera de la tarjeta.
            Row(
                horizontalArrangement = Arrangement.spacedBy(10.dp),
                modifier = Modifier
                    .align(Alignment.TopEnd)
                    .padding(top = RoundButtonEdgePadding, end = RoundButtonEdgePadding),
            ) {
                if (onOpenPip != null) {
                    PipButton(onClick = onOpenPip)
                }
                CloseButton(description = stringResource(R.string.detail_close), onClick = onClose)
            }

            // A la derecha, a la misma altura que la carátula: el volumen alineado con su borde
            // inferior y los controles centrados en el espacio que queda encima, con el mismo
            // hueco arriba (hasta el borde superior de la carátula) que abajo (hasta el volumen).
            Box(
                modifier = Modifier
                    .align(Alignment.TopEnd)
                    .padding(top = ARTWORK_TOP, end = 29.dp)
                    .size(VOLUME_WIDTH, ARTWORK_SIZE),
            ) {
                MediaControls(
                    isPlaying = session.isPlaying,
                    enabled = enabled,
                    onPrevious = onPrevious,
                    onPlayPause = onPlayPause,
                    onNext = onNext,
                    size = MediaControlsSize.Large,
                    // El relleno inferior del alto de la barra centra los controles en lo que queda encima.
                    modifier = Modifier
                        .align(Alignment.Center)
                        .padding(bottom = VOLUME_HEIGHT),
                )
                Box(Modifier.align(Alignment.BottomCenter)) {
                    VolumeBar(
                        appName = displayName(session.appKey),
                        audio = audio,
                        enabled = enabled,
                        onLevelChange = onVolumeChange,
                        onToggleMute = onToggleMute,
                    )
                }
            }
        }
    }
}

/**
 * Barra horizontal con el volumen de la app (su barra del mezclador de Windows).
 * Se toca o arrastra para fijar el nivel; el altavoz silencia la app.
 */
@Composable
internal fun VolumeBar(
    appName: String,
    audio: AudioSession?,
    enabled: Boolean,
    onLevelChange: (Int) -> Unit,
    onToggleMute: () -> Unit,
) {
    val shape = RoundedCornerShape(10.dp)
    val haptics = LocalHapticFeedback.current
    val isActive = enabled && audio != null
    val levelInput = rememberLevelInput(serverLevel = audio?.level, onLevelChange = onLevelChange)
    val level = levelInput.displayedLevel(audio?.level)
    // Al arrastrar, la barra sigue al dedo sin retraso (snap); un toque o un cambio desde
    // el mezclador de Windows se desliza hasta el nuevo nivel.
    val fillFraction by animateFloatAsState(
        targetValue = level / MAX_LEVEL.toFloat(),
        animationSpec = if (levelInput.isDragging) snap() else StDeskMotion.effects(),
        label = "volumen",
    )
    val description = stringResource(R.string.volume_description, appName)

    Box(
        contentAlignment = Alignment.CenterStart,
        modifier = Modifier
            .fillMaxWidth()
            .height(VOLUME_HEIGHT)
            .alpha(if (isActive) 1f else DISABLED_ALPHA)
            .clip(shape)
            // Pista de cristal; el relleno es blanco translúcido, como una capa más gruesa del mismo cristal.
            .glass(shape)
            .semantics {
                contentDescription = description
                progressBarRangeInfo = ProgressBarRangeInfo(level / MAX_LEVEL.toFloat(), 0f..1f)
            }
            .levelGestures(levelInput, enabled = isActive, orientation = Orientation.Horizontal),
    ) {
        // Parte rellena: crece desde la izquierda según el nivel.
        Box(
            modifier = Modifier
                .fillMaxHeight()
                .fillMaxWidth(fillFraction)
                .background(StDeskColors.GlassVolumeFill),
        )

        val isMuted = audio?.isMuted == true
        Icon(
            imageVector = if (isMuted) Icons.AutoMirrored.Filled.VolumeOff else Icons.AutoMirrored.Filled.VolumeUp,
            contentDescription = stringResource(if (isMuted) R.string.volume_unmute else R.string.volume_mute),
            tint = StDeskColors.Text,
            modifier = Modifier
                .padding(start = 4.dp)
                .size(SPEAKER_SIZE)
                .clip(CircleShape)
                .clickable(enabled = isActive, role = Role.Button) {
                    haptics.performHapticFeedback(HapticFeedbackType.LongPress)
                    onToggleMute()
                }
                .padding(2.dp),
        )
    }
}

// Medidas del diseño de Figma (pantalla "detalle").
private val DETAIL_WIDTH = 858.dp
private val DETAIL_HEIGHT = 350.dp
private val ARTWORK_TOP = 83.dp
private val ARTWORK_SIZE = 209.dp
private val LOGO_SIZE = 62.dp
private val TEXT_WIDTH = 240.dp
private val VOLUME_WIDTH = 340.dp
private val VOLUME_HEIGHT = 39.dp
private val SPEAKER_SIZE = 36.dp
private const val DISABLED_ALPHA = 0.4f

/** Opacidad del velo sobre el carrusel. */
private const val SCRIM_ALPHA = 0.72f

/** Cuánto color de la carátula se mezcla con el azul de fondo (0 = nada, 1 = todo). */
private const val ARTWORK_TINT = 0.35f

@Preview(widthDp = 916, heightDp = 412)
@Composable
private fun MediaDetailPreview() {
    STDeskTheme {
        MediaDetail(
            session = MediaSession(
                sourceApp = "SpotifyAB.SpotifyMusic_zpdnekdrzrea0!Spotify",
                title = "Laying on my porch while",
                artist = "Powfu, Slipfunc, Rxseboy",
            ),
            audio = AudioSession(app = "Spotify", level = 61),
            enabled = true,
            onClose = {},
            onPrevious = {},
            onPlayPause = {},
            onNext = {},
            onVolumeChange = {},
            onToggleMute = {},
        )
    }
}
