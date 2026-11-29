package io.github.chaucaaaron48.stdesk.data.protocol

import kotlinx.serialization.Serializable

/** Topics de estado conocidos (ver el catálogo de protocol/PROTOCOL.md). */
object Topics {
    // Convención de Kotlin: las constantes (`const val`) van en MAYÚSCULAS_CON_GUIONES.
    const val MEDIA_NOW_PLAYING = "media.nowPlaying"
}

/**
 * Datos del topic [Topics.MEDIA_NOW_PLAYING]: lo que suena en el PC.
 *
 * Todos los campos tienen valor por defecto: si el servidor omite alguno (o una
 * versión futura deja de enviarlo), la app sigue funcionando.
 */
@Serializable
data class NowPlaying(
    val hasSession: Boolean = false,
    val title: String = "",
    val artist: String = "",
    val albumTitle: String = "",
    val isPlaying: Boolean = false,
    val sourceApp: String = "",
)
