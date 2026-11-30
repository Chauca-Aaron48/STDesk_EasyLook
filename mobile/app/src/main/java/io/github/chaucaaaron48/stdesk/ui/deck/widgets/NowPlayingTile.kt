package io.github.chaucaaaron48.stdesk.ui.deck.widgets

import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.filled.MusicNote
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
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.text.style.TextOverflow
import androidx.compose.ui.tooling.preview.Preview
import androidx.compose.ui.unit.dp
import io.github.chaucaaaron48.stdesk.R
import io.github.chaucaaaron48.stdesk.data.protocol.NowPlaying
import io.github.chaucaaaron48.stdesk.ui.theme.STDeskTheme

/**
 * Muestra la canción que suena en el PC.
 *
 * @param nowPlaying datos del topic; null si aún no han llegado.
 */
@Composable
fun NowPlayingTile(nowPlaying: NowPlaying?, modifier: Modifier = Modifier) {
    Surface(
        shape = MaterialTheme.shapes.large,
        color = MaterialTheme.colorScheme.primaryContainer,
        modifier = modifier.fillMaxSize(),
    ) {
        Column(
            modifier = Modifier.padding(16.dp),
            verticalArrangement = Arrangement.spacedBy(4.dp, Alignment.CenterVertically),
        ) {
            if (nowPlaying == null || !nowPlaying.hasSession) {
                Row(verticalAlignment = Alignment.CenterVertically) {
                    Icon(Icons.Filled.MusicNote, contentDescription = null)
                    Text(
                        text = stringResource(R.string.now_playing_nothing),
                        style = MaterialTheme.typography.titleMedium,
                        modifier = Modifier.padding(start = 8.dp),
                    )
                }
            } else {
                Text(
                    text = nowPlaying.title,
                    style = MaterialTheme.typography.titleMedium,
                    maxLines = 2,
                    overflow = TextOverflow.Ellipsis,
                )
                Text(
                    text = nowPlaying.artist,
                    style = MaterialTheme.typography.bodyMedium,
                    maxLines = 1,
                    overflow = TextOverflow.Ellipsis,
                )
                PlaybackStatus(isPlaying = nowPlaying.isPlaying)
            }
        }
    }
}

@Composable
private fun PlaybackStatus(isPlaying: Boolean) {
    // copy(alpha): el mismo color del texto, pero más tenue.
    val color = LocalContentColor.current.copy(alpha = 0.7f)
    Row(verticalAlignment = Alignment.CenterVertically) {
        Icon(
            imageVector = if (isPlaying) Icons.Filled.PlayArrow else Icons.Filled.Pause,
            contentDescription = null,
            tint = color,
            modifier = Modifier.size(16.dp),
        )
        Text(
            text = stringResource(if (isPlaying) R.string.now_playing_playing else R.string.now_playing_paused),
            style = MaterialTheme.typography.labelSmall,
            color = color,
            modifier = Modifier.padding(start = 4.dp),
        )
    }
}

@Preview(widthDp = 300, heightDp = 100)
@Composable
private fun NowPlayingTilePreview() {
    STDeskTheme {
        NowPlayingTile(
            NowPlaying(hasSession = true, title = "Ain't In LA", artist = "Beachcrimes", isPlaying = true),
        )
    }
}
