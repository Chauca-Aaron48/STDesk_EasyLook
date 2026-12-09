package io.github.chaucaaaron48.stdesk.ui.home

import android.text.format.DateFormat
import androidx.compose.animation.core.animateFloatAsState
import androidx.compose.animation.core.tween
import androidx.compose.foundation.background
import androidx.compose.foundation.clickable
import androidx.compose.foundation.interaction.MutableInteractionSource
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.offset
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.platform.LocalContext
import androidx.compose.ui.platform.LocalDensity
import androidx.compose.ui.text.TextStyle
import androidx.compose.ui.tooling.preview.Preview
import androidx.compose.ui.unit.IntOffset
import androidx.compose.ui.unit.dp
import io.github.chaucaaaron48.stdesk.ui.theme.AbrilFatface
import io.github.chaucaaaron48.stdesk.ui.theme.STDeskTheme
import io.github.chaucaaaron48.stdesk.ui.theme.StDeskColors
import java.time.LocalTime
import java.time.format.DateTimeFormatter
import kotlin.random.Random
import kotlinx.coroutines.delay

/**
 * Salvapantallas: la hora en grande y muy tenue sobre fondo casi negro.
 *
 * Aparece tras un rato sin tocar la pantalla o con el botón del candado; tocar en
 * cualquier sitio vuelve al inicio. Como el deck mantiene la pantalla siempre
 * encendida, el reloj se desplaza unos dp cada minuto para no "quemar" el OLED
 * (los píxeles que muestran siempre lo mismo se desgastan antes que el resto).
 */
@Composable
fun ClockScreen(onDismiss: () -> Unit, modifier: Modifier = Modifier) {
    val context = LocalContext.current
    // Formato de 12 o 24 horas según los ajustes del teléfono, sin cero inicial ("9:05").
    val formatter = remember { DateTimeFormatter.ofPattern(if (DateFormat.is24HourFormat(context)) "H:mm" else "h:mm") }
    var now by remember { mutableStateOf(LocalTime.now()) }
    var shiftX by remember { mutableStateOf(0) }
    var shiftY by remember { mutableStateOf(0) }

    // Se despierta al empezar cada minuto: actualiza la hora y mueve el reloj.
    LaunchedEffect(Unit) {
        while (true) {
            now = LocalTime.now()
            shiftX = Random.nextInt(-MAX_SHIFT_DP, MAX_SHIFT_DP + 1)
            shiftY = Random.nextInt(-MAX_SHIFT_DP, MAX_SHIFT_DP + 1)
            delay(MILLIS_PER_MINUTE - System.currentTimeMillis() % MILLIS_PER_MINUTE)
        }
    }

    // El reloj se desliza a su nueva posición en lugar de saltar.
    val animatedShiftX by animateFloatAsState(shiftX.toFloat(), tween(SHIFT_ANIMATION_MILLIS), label = "relojX")
    val animatedShiftY by animateFloatAsState(shiftY.toFloat(), tween(SHIFT_ANIMATION_MILLIS), label = "relojY")

    // Tamaño en dp (no en sp): así el reloj no se sale de la pantalla aunque el usuario
    // tenga la letra del sistema más grande.
    val fontSize = with(LocalDensity.current) { CLOCK_SIZE.toSp() }

    Box(
        contentAlignment = Alignment.Center,
        modifier = modifier
            .fillMaxSize()
            .background(StDeskColors.ClockBackground)
            .clickable(interactionSource = remember { MutableInteractionSource() }, indication = null, onClick = onDismiss),
    ) {
        Text(
            text = now.format(formatter),
            style = TextStyle(fontFamily = AbrilFatface, fontSize = fontSize, color = StDeskColors.ClockText),
            maxLines = 1,
            // offset con lambda: el desplazamiento se aplica al dibujar, sin recomponer el texto.
            modifier = Modifier.offset { IntOffset(animatedShiftX.dp.roundToPx(), animatedShiftY.dp.roundToPx()) },
        )
    }
}

private val CLOCK_SIZE = 280.dp
private const val MAX_SHIFT_DP = 12
private const val MILLIS_PER_MINUTE = 60_000L
private const val SHIFT_ANIMATION_MILLIS = 1_500

@Preview(widthDp = 916, heightDp = 412)
@Composable
private fun ClockScreenPreview() {
    STDeskTheme {
        ClockScreen(onDismiss = {})
    }
}
