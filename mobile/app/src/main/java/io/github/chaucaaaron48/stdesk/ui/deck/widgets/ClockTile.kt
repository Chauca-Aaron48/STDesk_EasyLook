package io.github.chaucaaaron48.stdesk.ui.deck.widgets

import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.text.BasicText
import androidx.compose.foundation.text.TextAutoSize
import androidx.compose.material3.LocalContentColor
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Surface
import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.tooling.preview.Preview
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import io.github.chaucaaaron48.stdesk.ui.theme.STDeskTheme
import java.time.LocalDateTime
import java.time.format.DateTimeFormatter
import kotlinx.coroutines.delay

/**
 * Reloj con la hora del teléfono (no depende del PC).
 *
 * @param format patrón de java.time, p. ej. "HH:mm" o "HH:mm:ss". Si es inválido,
 * se usa "HH:mm".
 */
@Composable
fun ClockTile(format: String, modifier: Modifier = Modifier) {
    // remember(format): el formatter se crea una sola vez (no en cada redibujado),
    // salvo que cambie el formato.
    val formatter = remember(format) { formatterOrDefault(format) }
    var now by remember { mutableStateOf(LocalDateTime.now()) }

    // Corrutina ligada a este Composable: se cancela sola cuando desaparece.
    // Se despierta justo al empezar cada segundo para que el reloj no "salte".
    LaunchedEffect(Unit) {
        while (true) {
            now = LocalDateTime.now()
            delay(1_000 - System.currentTimeMillis() % 1_000)
        }
    }

    Surface(
        shape = MaterialTheme.shapes.large,
        color = MaterialTheme.colorScheme.tertiaryContainer,
        modifier = modifier.fillMaxSize(),
    ) {
        Box(contentAlignment = Alignment.Center, modifier = Modifier.padding(8.dp)) {
            // autoSize: ajusta el tamaño de letra al espacio de la celda.
            BasicText(
                text = now.format(formatter),
                style = MaterialTheme.typography.displaySmall.copy(color = LocalContentColor.current),
                maxLines = 1,
                autoSize = TextAutoSize.StepBased(minFontSize = 12.sp, maxFontSize = 48.sp),
            )
        }
    }
}

private fun formatterOrDefault(pattern: String): DateTimeFormatter =
    try {
        DateTimeFormatter.ofPattern(pattern)
    } catch (_: IllegalArgumentException) {
        DateTimeFormatter.ofPattern("HH:mm")
    }

@Preview(widthDp = 100, heightDp = 100)
@Composable
private fun ClockTilePreview() {
    STDeskTheme {
        ClockTile(format = "HH:mm")
    }
}
