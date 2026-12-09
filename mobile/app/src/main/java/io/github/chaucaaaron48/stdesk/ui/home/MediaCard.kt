package io.github.chaucaaaron48.stdesk.ui.home

import androidx.compose.animation.Crossfade
import androidx.compose.animation.animateColorAsState
import androidx.compose.foundation.Image
import androidx.compose.foundation.background
import androidx.compose.foundation.border
import androidx.compose.foundation.clickable
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.offset
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.filled.MusicNote
import androidx.compose.material3.Icon
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.remember
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clip
import androidx.compose.ui.graphics.asImageBitmap
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.graphics.compositeOver
import androidx.compose.ui.layout.ContentScale
import androidx.compose.ui.text.TextStyle
import androidx.compose.ui.text.style.TextOverflow
import androidx.compose.ui.tooling.preview.Preview
import androidx.compose.ui.unit.Dp
import androidx.compose.ui.unit.dp
import io.github.chaucaaaron48.stdesk.data.protocol.MediaSession
import io.github.chaucaaaron48.stdesk.data.artwork.LoadedArtwork
import io.github.chaucaaaron48.stdesk.ui.common.rememberArtwork
import io.github.chaucaaaron48.stdesk.ui.common.sharedCardModifiers
import io.github.chaucaaaron48.stdesk.ui.theme.StDeskMotion
import io.github.chaucaaaron48.stdesk.ui.theme.STDeskTheme
import io.github.chaucaaaron48.stdesk.ui.theme.StDeskColors
import io.github.chaucaaaron48.stdesk.ui.theme.StDeskType

/** Tamaño de una tarjeta del carrusel (diseño de Figma: 351 × 295). */
val MediaCardWidth = 351.dp
val MediaCardHeight = 295.dp

/** Esquinas de las tarjetas. */
val CardShape = RoundedCornerShape(30.dp)

/**
 * Tarjeta de una app en el carrusel: logo, carátula, título, artista y controles.
 * Al tocarla (fuera de los botones) se abre la tarjeta ampliada.
 *
 * @param onOpenPip abre el vídeo de la ventana flotante de esta app; null si no tiene
 * ninguna abierta (entonces no se muestra el botón).
 */
@Composable
fun MediaCard(
    session: MediaSession,
    enabled: Boolean,
    onOpen: () -> Unit,
    onPrevious: () -> Unit,
    onPlayPause: () -> Unit,
    onNext: () -> Unit,
    modifier: Modifier = Modifier,
    onOpenPip: (() -> Unit)? = null,
) {
    val shared = sharedCardModifiers(session.appKey, CardShape)
    val artwork = rememberArtwork(session.artworkId)
    val cardColor by artworkCardColor(session.appKey, artwork)
    Box(
        modifier = modifier
            .then(shared.card)
            .size(MediaCardWidth, MediaCardHeight)
            .clip(CardShape)
            .background(cardColor)
            .border(1.dp, StDeskColors.CardBorder, CardShape)
            .clickable(onClick = onOpen),
    ) {
        Row(
            verticalAlignment = Alignment.CenterVertically,
            modifier = Modifier
                // Con el botón de imagen en imagen, el texto deja libre su esquina.
                .padding(start = 21.dp, top = 25.dp, end = if (onOpenPip != null) 16.dp + RoundButtonSize else 16.dp)
                .height(ARTWORK_SIZE),
        ) {
            Artwork(artwork = artwork, size = ARTWORK_SIZE, modifier = shared.artwork)
            TrackInfo(
                session = session,
                titleStyle = StDeskType.CardTitle,
                artistStyle = StDeskType.CardArtist,
                modifier = Modifier.padding(start = 9.dp),
            )
        }

        // El logo va después de la carátula para quedar encima de su esquina, como en el diseño.
        AppLogo(
            appKey = session.appKey,
            appIconId = session.appIconId,
            modifier = Modifier.offset(x = 9.dp, y = 3.dp).then(shared.logo).size(LOGO_SIZE),
        )

        if (onOpenPip != null) {
            PipButton(
                onClick = onOpenPip,
                modifier = Modifier
                    .align(Alignment.TopEnd)
                    .padding(top = RoundButtonEdgePadding, end = RoundButtonEdgePadding),
            )
        }

        MediaControls(
            isPlaying = session.isPlaying,
            enabled = enabled,
            onPrevious = onPrevious,
            onPlayPause = onPlayPause,
            onNext = onNext,
            modifier = Modifier
                .align(Alignment.BottomCenter)
                .padding(bottom = 22.dp),
        )
    }
}

/**
 * Carátula de la canción o miniatura del vídeo, tal como la da Windows. Mientras se
 * descarga, o si la app no da ninguna, se ve una nota musical. Al cambiar de canción, la
 * nueva carátula aparece con un fundido.
 */
@Composable
internal fun Artwork(artwork: LoadedArtwork?, size: Dp, modifier: Modifier = Modifier) {
    Box(
        modifier = modifier
            .size(size)
            .clip(RoundedCornerShape(5.dp))
            .background(StDeskColors.ArtworkPlaceholder),
    ) {
        Crossfade(targetState = artwork, animationSpec = StDeskMotion.slowEffects(), label = "caratula") { loaded ->
            if (loaded != null) {
                // remember: convertir el Bitmap de Android al tipo de Compose solo una vez.
                val image = remember(loaded) { loaded.bitmap.asImageBitmap() }
                Image(
                    bitmap = image,
                    contentDescription = null,
                    // Crop: llena el cuadrado aunque la imagen sea rectangular (vídeos 16:9).
                    contentScale = ContentScale.Crop,
                    modifier = Modifier.fillMaxSize(),
                )
            } else {
                Box(contentAlignment = Alignment.Center, modifier = Modifier.fillMaxSize()) {
                    Icon(
                        imageVector = Icons.Filled.MusicNote,
                        contentDescription = null,
                        tint = StDeskColors.TextSecondary,
                        modifier = Modifier.size(size / 3),
                    )
                }
            }
        }
    }
}

@Composable
internal fun artworkCardColor(appKey: String, artwork: LoadedArtwork?) = animateColorAsState(
    targetValue = artwork?.color?.let {
        val color = Color(it)
        // Eleva los tonos oscuros y limita los claros para separar la tarjeta del fondo.
        Color(
            0.18f + color.red * 0.22f,
            0.18f + color.green * 0.22f,
            0.18f + color.blue * 0.22f,
        )
    } ?: cardTintFor(appKey).compositeOver(StDeskColors.Background),
    animationSpec = StDeskMotion.slowEffects(),
    label = "color de tarjeta",
)

/** Título y artista. Sin título (algunas webs no lo dan), se muestra el nombre de la app. */
@Composable
fun TrackInfo(session: MediaSession, titleStyle: TextStyle, artistStyle: TextStyle, modifier: Modifier = Modifier) {
    Column(verticalArrangement = Arrangement.spacedBy(2.dp), modifier = modifier) {
        Text(
            text = session.title.ifBlank { displayName(session.appKey) },
            style = titleStyle,
            maxLines = 2,
            overflow = TextOverflow.Ellipsis,
        )
        if (session.artist.isNotBlank()) {
            Text(text = session.artist, style = artistStyle, maxLines = 1, overflow = TextOverflow.Ellipsis)
        }
    }
}

private val ARTWORK_SIZE = 140.dp
private val LOGO_SIZE = 56.dp

@Preview(widthDp = 380, heightDp = 320)
@Composable
private fun MediaCardPreview() {
    STDeskTheme {
        Box(Modifier.background(StDeskColors.Background).padding(12.dp)) {
            MediaCard(
                session = MediaSession(
                    sourceApp = "SpotifyAB.SpotifyMusic_zpdnekdrzrea0!Spotify",
                    title = "Laying on my porch while",
                    artist = "Powfu, Slipfunc, Rxseboy",
                    isPlaying = false,
                ),
                enabled = true,
                onOpen = {},
                onPrevious = {},
                onPlayPause = {},
                onNext = {},
            )
        }
    }
}
