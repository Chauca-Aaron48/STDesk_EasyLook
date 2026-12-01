package io.github.chaucaaaron48.stdesk.data.protocol

import kotlinx.serialization.Serializable

/** Topics de estado conocidos (ver el catálogo de protocol/PROTOCOL.md). */
object Topics {
    // Convención de Kotlin: las constantes (`const val`) van en MAYÚSCULAS_CON_GUIONES.
    const val MEDIA_NOW_PLAYING = "media.nowPlaying"
    const val MEDIA_SESSIONS = "media.sessions"
    const val AUDIO_SESSIONS = "audio.sessions"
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

/** Datos del topic [Topics.MEDIA_SESSIONS]: todas las apps que reproducen a la vez. */
@Serializable
data class MediaSessions(
    val sessions: List<MediaSession> = emptyList(),
) {
    /**
     * Sesión de la app indicada por el filtro [source] ("spotify", "brave"...), o null
     * si no está abierta.
     *
     * Misma regla que el servidor (PROTOCOL.md → "Filtro de app"): [source] se busca
     * dentro de [MediaSession.sourceApp] sin distinguir mayúsculas y, si encajan
     * varias, se prefiere la actual.
     */
    fun find(source: String): MediaSession? {
        val matches = sessions.filter { it.sourceApp.contains(source, ignoreCase = true) }
        return matches.firstOrNull { it.isCurrent } ?: matches.firstOrNull()
    }
}

/** Una app que reproduce en el PC (una entrada de [MediaSessions]). */
@Serializable
data class MediaSession(
    val sourceApp: String = "",
    val title: String = "",
    val artist: String = "",
    val albumTitle: String = "",
    val isPlaying: Boolean = false,
    val isCurrent: Boolean = false,
) {
    /** La misma información en el formato que usa la tarjeta de "ahora suena". */
    fun toNowPlaying() = NowPlaying(
        hasSession = true,
        title = title,
        artist = artist,
        albumTitle = albumTitle,
        isPlaying = isPlaying,
        sourceApp = sourceApp,
    )
}

/** Datos del topic [Topics.AUDIO_SESSIONS]: el volumen de cada app del mezclador de Windows. */
@Serializable
data class AudioSessions(
    val sessions: List<AudioSession> = emptyList(),
) {
    /**
     * Sesión de la app indicada por [source], o null si no tiene audio.
     *
     * Misma regla que el servidor: se prefiere el nombre exacto ("brave" antes que
     * "BraveUpdate") y, si no hay, el primero que lo contiene, sin distinguir mayúsculas.
     */
    fun find(source: String): AudioSession? {
        val matches = sessions.filter { it.app.contains(source, ignoreCase = true) }
        return matches.firstOrNull { it.app.equals(source, ignoreCase = true) } ?: matches.firstOrNull()
    }
}

/**
 * Una app del mezclador de volumen (una entrada de [AudioSessions]).
 *
 * @property app nombre del proceso ("Spotify", "brave").
 * @property level volumen de 0 a 100, relativo al volumen general.
 */
@Serializable
data class AudioSession(
    val app: String = "",
    val level: Int = 0,
    val isMuted: Boolean = false,
)
