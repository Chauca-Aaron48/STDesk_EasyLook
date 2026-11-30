package io.github.chaucaaaron48.stdesk.ui.deck.widgets

import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.automirrored.filled.VolumeDown
import androidx.compose.material.icons.automirrored.filled.VolumeOff
import androidx.compose.material.icons.automirrored.filled.VolumeUp
import androidx.compose.material.icons.filled.Pause
import androidx.compose.material.icons.filled.PlayArrow
import androidx.compose.material.icons.filled.SkipNext
import androidx.compose.material.icons.filled.SkipPrevious
import androidx.compose.material.icons.filled.TouchApp
import androidx.compose.material3.Icon
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Surface
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.alpha
import androidx.compose.ui.graphics.vector.ImageVector
import androidx.compose.ui.hapticfeedback.HapticFeedbackType
import androidx.compose.ui.platform.LocalHapticFeedback
import androidx.compose.ui.text.style.TextAlign
import androidx.compose.ui.text.style.TextOverflow
import androidx.compose.ui.tooling.preview.Preview
import androidx.compose.ui.unit.dp
import io.github.chaucaaaron48.stdesk.ui.theme.STDeskTheme

/**
 * Botón del deck: icono + texto. Al pulsarlo vibra levemente y ejecuta [onClick].
 *
 * @param iconName nombre del icono que envía el PC en el layout ("skip_next"...).
 * @param isMediaPlaying si hay música sonando; el icono "play_pause" cambia según esto.
 */
@Composable
fun DeckButton(
    label: String,
    iconName: String?,
    isMediaPlaying: Boolean,
    enabled: Boolean,
    onClick: () -> Unit,
    modifier: Modifier = Modifier,
) {
    val haptics = LocalHapticFeedback.current

    Surface(
        onClick = {
            haptics.performHapticFeedback(HapticFeedbackType.LongPress)
            onClick()
        },
        enabled = enabled,
        shape = MaterialTheme.shapes.large,
        color = MaterialTheme.colorScheme.secondaryContainer,
        modifier = modifier
            .fillMaxSize()
            .alpha(if (enabled) 1f else DISABLED_ALPHA),
    ) {
        Column(
            modifier = Modifier.padding(8.dp),
            verticalArrangement = Arrangement.spacedBy(4.dp, Alignment.CenterVertically),
            horizontalAlignment = Alignment.CenterHorizontally,
        ) {
            Icon(
                imageVector = iconFor(iconName, isMediaPlaying),
                contentDescription = null, // el texto de debajo ya describe el botón
                modifier = Modifier.size(32.dp),
            )
            Text(
                text = label,
                style = MaterialTheme.typography.labelMedium,
                textAlign = TextAlign.Center,
                maxLines = 1,
                overflow = TextOverflow.Ellipsis,
            )
        }
    }
}

/**
 * Traduce el nombre de icono del layout a un icono de Material. Los nombres
 * desconocidos usan un icono genérico en lugar de fallar.
 */
private fun iconFor(name: String?, isMediaPlaying: Boolean): ImageVector = when (name) {
    "play_pause" -> if (isMediaPlaying) Icons.Filled.Pause else Icons.Filled.PlayArrow
    "skip_next" -> Icons.Filled.SkipNext
    "skip_previous" -> Icons.Filled.SkipPrevious
    "volume_up" -> Icons.AutoMirrored.Filled.VolumeUp
    "volume_down" -> Icons.AutoMirrored.Filled.VolumeDown
    "volume_off" -> Icons.AutoMirrored.Filled.VolumeOff
    else -> Icons.Filled.TouchApp
}

private const val DISABLED_ALPHA = 0.4f

@Preview(widthDp = 100, heightDp = 100)
@Composable
private fun DeckButtonPreview() {
    STDeskTheme {
        DeckButton(label = "Next", iconName = "skip_next", isMediaPlaying = false, enabled = true, onClick = {})
    }
}
