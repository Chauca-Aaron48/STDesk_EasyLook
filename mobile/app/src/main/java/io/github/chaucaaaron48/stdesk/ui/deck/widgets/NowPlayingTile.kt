package io.github.chaucaaaron48.stdesk.ui.deck.widgets

import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.filled.MusicNote
import androidx.compose.material.icons.filled.MusicOff
import androidx.compose.material.icons.filled.Pause
import androidx.compose.material.icons.filled.PlayArrow
import androidx.compose.material3.Icon
import androidx.compose.material3.LocalContentColor
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Surface
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.graphics.vector.ImageVector
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.text.style.TextOverflow
import androidx.compose.ui.tooling.preview.Preview
import androidx.compose.ui.unit.dp
import io.github.chaucaaaron48.stdesk.R
import io.github.chaucaaaron48.stdesk.data.protocol.NowPlaying
import io.github.chaucaaaron48.stdesk.ui.theme.STDeskTheme

/**
 * Muestra una canción: cabecera (app y estado), título y artista.
 *
 * @param nowPlaying datos de la sesión; null si no hay ninguna (o aún no han llegado).
 * @param sourceLabel nombre de la app a la que pertenece la tarjeta ("Spotify"), o
 * null si muestra la sesión actual, sea cual sea.
 */
@Composable
fun NowPlayingTile(nowPlaying: NowPlaying?, sourceLabel: String?, modifier: Modifier = Modifier) {
    val hasSession = nowPlaying != null && nowPlaying.hasSession

    Surface(
        shape = MaterialTheme.shapes.large,
        color = MaterialTheme.colorScheme.primaryContainer,
        modifier = modifier.fillMaxSize(),
    ) {
        Column(
            modifier = Modifier.padding(horizontal = 14.dp, vertical = 10.dp),
            verticalArrangement = Arrangement.spacedBy(2.dp, Alignment.CenterVertically),
        ) {
            if (nowPlaying != null && hasSession) {
                Header(
                    icon = if (nowPlaying.isPlaying) Icons.Filled.PlayArrow else Icons.Filled.Pause,
                    text = headerText(
                        sourceLabel,
                        stringResource(if (nowPlaying.isPlaying) R.string.now_playing_playing else R.string.now_playing_paused),
                    ),
                )
                Text(
                    text = nowPlaying.title,
                    style = MaterialTheme.typography.titleSmall,
                    maxLines = 1,
                    overflow = TextOverflow.Ellipsis,
                )
                Text(
                    text = nowPlaying.artist,
                    style = MaterialTheme.typography.bodySmall,
                    maxLines = 1,
                    overflow = TextOverflow.Ellipsis,
                )
            } else {
                // Sin sesión: "Spotify no está abierto" o, sin app concreta, "Nada sonando".
                Header(
                    icon = if (sourceLabel != null) Icons.Filled.MusicOff else Icons.Filled.MusicNote,
                    text = if (sourceLabel != null) {
                        stringResource(R.string.now_playing_app_closed, sourceLabel)
                    } else {
                        stringResource(R.string.now_playing_nothing)
                    },
                )
            }
        }
    }
}

/** "Spotify · Reproduciendo" o, sin app concreta, solo "Reproduciendo". */
private fun headerText(sourceLabel: String?, status: String): String =
    if (sourceLabel != null) "$sourceLabel · $status" else status

@Composable
private fun Header(icon: ImageVector, text: String) {
    // copy(alpha): el mismo color del texto, pero más tenue.
    val color = LocalContentColor.current.copy(alpha = 0.7f)
    Row(verticalAlignment = Alignment.CenterVertically) {
        Icon(imageVector = icon, contentDescription = null, tint = color, modifier = Modifier.size(14.dp))
        Text(
            text = text,
            style = MaterialTheme.typography.labelSmall,
            color = color,
            maxLines = 1,
            overflow = TextOverflow.Ellipsis,
            modifier = Modifier.padding(start = 4.dp),
        )
    }
}

@Preview(widthDp = 300, heightDp = 90)
@Composable
private fun NowPlayingTilePreview() {
    STDeskTheme {
        NowPlayingTile(
            nowPlaying = NowPlaying(hasSession = true, title = "Ain't In LA", artist = "Beachcrimes", isPlaying = true),
            sourceLabel = "Spotify",
        )
    }
}

@Preview(widthDp = 300, heightDp = 90)
@Composable
private fun NowPlayingTileClosedPreview() {
    STDeskTheme {
        NowPlayingTile(nowPlaying = null, sourceLabel = "Spotify")
    }
}
