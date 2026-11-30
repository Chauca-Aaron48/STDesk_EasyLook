package io.github.chaucaaaron48.stdesk.ui.deck

import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.BoxWithConstraints
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.offset
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.runtime.Composable
import androidx.compose.runtime.key
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.unit.dp
import io.github.chaucaaaron48.stdesk.data.protocol.ButtonWidget
import io.github.chaucaaaron48.stdesk.data.protocol.ClockWidget
import io.github.chaucaaaron48.stdesk.data.protocol.DeckLayout
import io.github.chaucaaaron48.stdesk.data.protocol.NowPlayingWidget
import io.github.chaucaaaron48.stdesk.data.protocol.ProtocolCodec
import io.github.chaucaaaron48.stdesk.data.protocol.Topics
import io.github.chaucaaaron48.stdesk.data.protocol.Widget
import io.github.chaucaaaron48.stdesk.ui.deck.widgets.ClockTile
import io.github.chaucaaaron48.stdesk.ui.deck.widgets.DeckButton
import io.github.chaucaaaron48.stdesk.ui.deck.widgets.NowPlayingTile
import kotlinx.serialization.json.JsonElement

/**
 * Dibuja la cuadrícula del layout: cada widget se coloca en su celda
 * (column, row) y ocupa columnSpan × rowSpan celdas.
 *
 * Las celdas son cuadradas: se calcula el tamaño máximo que cabe en pantalla y la
 * cuadrícula se centra.
 */
@Composable
fun DeckGrid(
    layout: DeckLayout,
    topics: Map<String, JsonElement>,
    enabled: Boolean,
    onInvoke: (String) -> Unit,
    modifier: Modifier = Modifier,
) {
    val columns = layout.columns.coerceAtLeast(1)
    val rows = layout.rows.coerceAtLeast(1)

    // El estado de reproducción decide si el botón play/pause muestra ▶ o ⏸.
    val nowPlaying = topics[Topics.MEDIA_NOW_PLAYING]?.let(ProtocolCodec::decodeNowPlaying)

    // BoxWithConstraints: da acceso al espacio disponible (maxWidth, maxHeight)
    // para calcular el tamaño de las celdas.
    BoxWithConstraints(modifier = modifier.fillMaxSize()) {
        val cellSize = minOf(maxWidth / columns, maxHeight / rows)

        Box(
            modifier = Modifier
                .align(Alignment.Center)
                .size(width = cellSize * columns, height = cellSize * rows),
        ) {
            for (widget in layout.widgets) {
                // key(): ayuda a Compose a reconocer cada widget aunque cambie el orden.
                key(widget.id) {
                    Box(
                        modifier = Modifier
                            .offset(x = cellSize * widget.column, y = cellSize * widget.row)
                            .size(width = cellSize * widget.columnSpan, height = cellSize * widget.rowSpan)
                            .padding(6.dp),
                    ) {
                        WidgetContent(
                            widget = widget,
                            topics = topics,
                            isMediaPlaying = nowPlaying?.isPlaying == true,
                            enabled = enabled,
                            onInvoke = onInvoke,
                        )
                    }
                }
            }
        }
    }
}

/**
 * Elige el Composable de cada tipo de widget.
 *
 * Como [Widget] es `sealed`, este `when` no compila si falta algún tipo: al añadir
 * un widget nuevo al protocolo, el compilador obliga a dibujarlo aquí.
 */
@Composable
private fun WidgetContent(
    widget: Widget,
    topics: Map<String, JsonElement>,
    isMediaPlaying: Boolean,
    enabled: Boolean,
    onInvoke: (String) -> Unit,
) {
    when (widget) {
        is ButtonWidget -> DeckButton(
            label = widget.label,
            iconName = widget.icon,
            isMediaPlaying = isMediaPlaying,
            enabled = enabled,
            onClick = { onInvoke(widget.action) },
        )

        is NowPlayingWidget -> NowPlayingTile(
            nowPlaying = topics[widget.state]?.let(ProtocolCodec::decodeNowPlaying),
        )

        is ClockWidget -> ClockTile(format = widget.format)
    }
}
