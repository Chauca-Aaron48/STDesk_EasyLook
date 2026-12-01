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
import io.github.chaucaaaron48.stdesk.data.protocol.AudioActions
import io.github.chaucaaaron48.stdesk.data.protocol.AudioSessions
import io.github.chaucaaaron48.stdesk.data.protocol.ButtonWidget
import io.github.chaucaaaron48.stdesk.data.protocol.ClockWidget
import io.github.chaucaaaron48.stdesk.data.protocol.DeckLayout
import io.github.chaucaaaron48.stdesk.data.protocol.MediaSessions
import io.github.chaucaaaron48.stdesk.data.protocol.NowPlaying
import io.github.chaucaaaron48.stdesk.data.protocol.NowPlayingWidget
import io.github.chaucaaaron48.stdesk.data.protocol.ProtocolCodec
import io.github.chaucaaaron48.stdesk.data.protocol.SOURCE_ARGUMENT
import io.github.chaucaaaron48.stdesk.data.protocol.Topics
import io.github.chaucaaaron48.stdesk.data.protocol.VolumeWidget
import io.github.chaucaaaron48.stdesk.data.protocol.Widget
import io.github.chaucaaaron48.stdesk.ui.deck.widgets.ClockTile
import io.github.chaucaaaron48.stdesk.ui.deck.widgets.DeckButton
import io.github.chaucaaaron48.stdesk.ui.deck.widgets.NowPlayingTile
import io.github.chaucaaaron48.stdesk.ui.deck.widgets.VolumeTile
import kotlinx.serialization.json.JsonElement
import kotlinx.serialization.json.JsonObject
import kotlinx.serialization.json.buildJsonObject
import kotlinx.serialization.json.put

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
    onInvoke: (action: String, args: JsonObject?) -> Unit,
    modifier: Modifier = Modifier,
) {
    val columns = layout.columns.coerceAtLeast(1)
    val rows = layout.rows.coerceAtLeast(1)

    // Se interpretan una sola vez por redibujado y se comparten entre todos los widgets.
    val media = MediaState(
        current = topics[Topics.MEDIA_NOW_PLAYING]?.let(ProtocolCodec::decodeNowPlaying),
        sessions = topics[Topics.MEDIA_SESSIONS]?.let(ProtocolCodec::decodeMediaSessions),
    )
    val audio = topics[Topics.AUDIO_SESSIONS]?.let(ProtocolCodec::decodeAudioSessions)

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
                            media = media,
                            audio = audio,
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
 * Lo que la app sabe de la música del PC.
 *
 * @property current la sesión actual (topic "media.nowPlaying").
 * @property sessions todas las sesiones (topic "media.sessions"); null si el servidor
 * aún no lo ha enviado (p. ej. un servidor antiguo).
 */
private data class MediaState(val current: NowPlaying?, val sessions: MediaSessions?) {

    /**
     * Qué mostrar para una app concreta ([source]) o, sin ella, para la sesión actual.
     *
     * Si el servidor no envía "media.sessions" (versión antigua), se usa la sesión
     * actual: mejor mostrar algo que una tarjeta vacía.
     */
    fun nowPlayingFor(source: String?): NowPlaying? {
        if (source == null || sessions == null) return current
        return sessions.find(source)?.toNowPlaying()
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
    media: MediaState,
    audio: AudioSessions?,
    enabled: Boolean,
    onInvoke: (action: String, args: JsonObject?) -> Unit,
) {
    when (widget) {
        is ButtonWidget -> DeckButton(
            label = widget.label,
            iconName = widget.icon,
            // Un botón de Spotify muestra ▶/⏸ según Spotify, no según la app actual.
            isMediaPlaying = media.nowPlayingFor(widget.source)?.isPlaying == true,
            enabled = enabled,
            onClick = { onInvoke(widget.action, widget.args) },
        )

        is NowPlayingWidget -> NowPlayingTile(
            nowPlaying = if (widget.source != null) {
                media.nowPlayingFor(widget.source)
            } else {
                topics[widget.state]?.let(ProtocolCodec::decodeNowPlaying)
            },
            sourceLabel = widget.source?.let(::displayName),
        )

        is ClockWidget -> ClockTile(format = widget.format)

        // Sin "audio.sessions" (servidor antiguo) la sesión es null y la barra sale desactivada.
        is VolumeWidget -> VolumeTile(
            sourceLabel = displayName(widget.source),
            session = audio?.find(widget.source),
            enabled = enabled,
            onLevelChange = { level ->
                onInvoke(
                    AudioActions.SET_VOLUME,
                    buildJsonObject {
                        put(SOURCE_ARGUMENT, widget.source)
                        put(AudioActions.LEVEL_ARGUMENT, level)
                    },
                )
            },
            onToggleMute = {
                onInvoke(AudioActions.TOGGLE_MUTE, buildJsonObject { put(SOURCE_ARGUMENT, widget.source) })
            },
        )
    }
}

/** Convierte un filtro de app en un nombre para mostrar: "spotify" → "Spotify". */
private fun displayName(source: String): String = source.replaceFirstChar { it.uppercase() }
