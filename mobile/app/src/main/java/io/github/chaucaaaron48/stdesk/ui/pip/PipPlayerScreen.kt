package io.github.chaucaaaron48.stdesk.ui.pip

import androidx.activity.compose.BackHandler
import androidx.compose.animation.AnimatedVisibility
import androidx.compose.animation.fadeIn
import androidx.compose.animation.fadeOut
import androidx.compose.foundation.Image
import androidx.compose.foundation.background
import androidx.compose.foundation.clickable
import androidx.compose.foundation.interaction.MutableInteractionSource
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.padding
import androidx.compose.material3.CircularProgressIndicator
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Text
import androidx.compose.material3.TextButton
import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableIntStateOf
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.produceState
import androidx.compose.runtime.remember
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.graphics.Brush
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.graphics.ImageBitmap
import androidx.compose.ui.graphics.asImageBitmap
import androidx.compose.ui.layout.ContentScale
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.unit.dp
import io.github.chaucaaaron48.stdesk.R
import io.github.chaucaaaron48.stdesk.data.protocol.MediaActions
import io.github.chaucaaaron48.stdesk.data.protocol.MediaSession
import io.github.chaucaaaron48.stdesk.data.protocol.PipWindow
import io.github.chaucaaaron48.stdesk.data.protocol.VideoSources
import io.github.chaucaaaron48.stdesk.data.video.VideoStreamClient
import io.github.chaucaaaron48.stdesk.ui.home.CloseButton
import io.github.chaucaaaron48.stdesk.ui.home.MediaControls
import io.github.chaucaaaron48.stdesk.ui.home.RoundButtonEdgePadding
import io.github.chaucaaaron48.stdesk.ui.theme.StDeskColors
import io.github.chaucaaaron48.stdesk.ui.theme.StDeskMotion
import java.io.IOException
import kotlinx.coroutines.delay

/** Tiempo que se ven los controles antes de ocultarse solos mientras se reproduce. */
private const val CONTROLS_TIMEOUT_MILLIS = 3_000L

/** Estado del vídeo en el teléfono. */
private sealed interface PlayerState {
    data object Connecting : PlayerState

    data class Playing(val frame: ImageBitmap) : PlayerState

    /** El PC cerró el vídeo: la ventana flotante ya no existe. */
    data object Ended : PlayerState

    /** Se cortó la conexión del vídeo. */
    data object Failed : PlayerState
}

/**
 * Reproductor de la ventana flotante del navegador: muestra en directo lo que se ve en
 * ella y permite pausar o cambiar de vídeo con las acciones `media.*` de su navegador.
 *
 * Tocar la pantalla muestra u oculta los controles.
 *
 * @param session sesión multimedia del navegador que abrió la ventana (para saber si está
 * reproduciendo); null si el navegador no publica ninguna.
 * @param onInvoke envía una acción `media.*` dirigida al navegador.
 */
@Composable
fun PipPlayerScreen(
    pip: PipWindow,
    session: MediaSession?,
    httpBaseUrl: String,
    videoStreamClient: VideoStreamClient,
    enabled: Boolean,
    onInvoke: (action: String) -> Unit,
    onClose: () -> Unit,
    modifier: Modifier = Modifier,
) {
    BackHandler(onBack = onClose)

    // Cada intento abre un vídeo nuevo; "Reintentar" suma uno y relanza produceState.
    var attempt by remember { mutableIntStateOf(0) }
    val player by produceState<PlayerState>(PlayerState.Connecting, httpBaseUrl, attempt) {
        value = PlayerState.Connecting
        value = try {
            videoStreamClient.frames(httpBaseUrl, VideoSources.PIP).collect { frame ->
                value = PlayerState.Playing(frame.asImageBitmap())
            }
            PlayerState.Ended
        } catch (_: IOException) {
            PlayerState.Failed
        }
    }

    // Los controles se ocultan solos mientras hay vídeo; cada toque los muestra otra vez.
    var controlsVisible by remember { mutableStateOf(true) }
    var touchCount by remember { mutableIntStateOf(0) }
    val isPlaying = player is PlayerState.Playing
    LaunchedEffect(controlsVisible, touchCount, isPlaying) {
        if (controlsVisible && isPlaying) {
            delay(CONTROLS_TIMEOUT_MILLIS)
            controlsVisible = false
        }
    }

    Box(
        modifier = modifier
            .fillMaxSize()
            .background(Color.Black)
            .clickable(interactionSource = remember { MutableInteractionSource() }, indication = null) {
                controlsVisible = !controlsVisible
                touchCount++
            },
    ) {
        when (val current = player) {
            is PlayerState.Playing -> Image(
                bitmap = current.frame,
                contentDescription = pip.title,
                contentScale = ContentScale.Fit,
                modifier = Modifier.fillMaxSize(),
            )

            PlayerState.Connecting -> CircularProgressIndicator(
                color = StDeskColors.Control,
                modifier = Modifier.align(Alignment.Center),
            )

            PlayerState.Ended, PlayerState.Failed -> PlayerMessage(
                text = stringResource(
                    if (current == PlayerState.Ended) R.string.pip_ended else R.string.pip_failed,
                ),
                onRetry = { attempt++ },
                modifier = Modifier.align(Alignment.Center),
            )
        }


        // Los controles de reproducción se ocultan solos; no hay barra de título encima del vídeo.
        AnimatedVisibility(
            visible = session != null && (controlsVisible || player !is PlayerState.Playing),
            enter = fadeIn(StDeskMotion.effects()),
            exit = fadeOut(StDeskMotion.effects()),
            modifier = Modifier.align(Alignment.BottomCenter),
        ) {
            if (session != null) {
                PlaybackControls(
                    session = session,
                    enabled = enabled,
                    onInvoke = { action ->
                        touchCount++
                        onInvoke(action)
                    },
                )
            }
        }

        // Cerrar siempre está a la vista y es el mismo botón que el del detalle de una tarjeta,
        // en la misma esquina.
        CloseButton(
            description = stringResource(R.string.pip_close),
            onClick = onClose,
            modifier = Modifier
                .align(Alignment.TopEnd)
                .padding(top = RoundButtonEdgePadding, end = RoundButtonEdgePadding),
        )
    }
}

/** Anterior, reproducir/pausar y siguiente, abajo y sobre un degradado para que se lean sobre cualquier vídeo. */
@Composable
private fun PlaybackControls(
    session: MediaSession,
    enabled: Boolean,
    onInvoke: (action: String) -> Unit,
) {
    Box(
        contentAlignment = Alignment.Center,
        modifier = Modifier
            .fillMaxWidth()
            .background(Brush.verticalGradient(listOf(Color.Transparent, SCRIM)))
            .padding(vertical = 20.dp),
    ) {
        MediaControls(
            isPlaying = session.isPlaying,
            enabled = enabled,
            onPrevious = { onInvoke(MediaActions.PREVIOUS) },
            onPlayPause = { onInvoke(MediaActions.PLAY_PAUSE) },
            onNext = { onInvoke(MediaActions.NEXT) },
        )
    }
}

/** "La ventana flotante se cerró" / "Se cortó el vídeo", con un botón para volver a intentarlo. */
@Composable
private fun PlayerMessage(text: String, onRetry: () -> Unit, modifier: Modifier = Modifier) {
    Column(horizontalAlignment = Alignment.CenterHorizontally, modifier = modifier) {
        Text(text = text, style = MaterialTheme.typography.titleLarge, color = StDeskColors.TextSecondary)
        TextButton(onClick = onRetry) {
            Text(text = stringResource(R.string.pip_retry), color = StDeskColors.Text)
        }
    }
}

/** Velo oscuro detrás de los controles. */
private val SCRIM = Color(0x99000000)
