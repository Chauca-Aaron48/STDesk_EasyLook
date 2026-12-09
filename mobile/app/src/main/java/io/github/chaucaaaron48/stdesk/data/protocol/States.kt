package io.github.chaucaaaron48.stdesk.data.protocol

import kotlinx.serialization.Serializable

/** Topics de estado conocidos (ver el catálogo de protocol/PROTOCOL.md). */
object Topics {
    // Convención de Kotlin: las constantes (`const val`) van en MAYÚSCULAS_CON_GUIONES.
    const val MEDIA_NOW_PLAYING = "media.nowPlaying"
    const val MEDIA_SESSIONS = "media.sessions"
    const val AUDIO_SESSIONS = "audio.sessions"
    const val PIP_WINDOW = "pip.window"
}

/** Fuentes de vídeo del PC, en `/video/{id}`. */
object VideoSources {
    /** La ventana flotante (imagen en imagen) del navegador. */
    const val PIP = "pip"
}

/**
 * Datos del topic [Topics.PIP_WINDOW]: si hay una ventana flotante de imagen en imagen
 * abierta en el PC que se pueda ver en el teléfono.
 *
 * @property sourceApp navegador que la abrió ("brave"); sirve de `source` para las
 * acciones `media.*` (pausar el vídeo).
 */
@Serializable
data class PipWindow(
    val isOpen: Boolean = false,
    val sourceApp: String = "",
    val title: String = "",
    val width: Int = 0,
    val height: Int = 0,
)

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

    /**
     * Una sesión por app, en el orden en que llegan. Si una app tiene varias (p. ej. dos
     * ventanas de Brave), se queda la misma que el servidor elegiría con su "source": la
     * actual o, si no, la primera. Así los botones de la tarjeta controlan lo que muestra.
     */
    fun byApp(): List<MediaSession> =
        sessions.groupBy { it.appKey }.values.map { group ->
            group.firstOrNull { it.isCurrent } ?: group.first()
        }
}

/**
 * Ordena las sesiones según el orden que eligió el usuario en el dock ([order], lista de
 * appKey). Las apps que no están en [order] (nuevas) van al final, en el orden de llegada.
 */
fun List<MediaSession>.sortedByOrder(order: List<String>): List<MediaSession> {
    val position = order.withIndex().associate { (index, appKey) -> appKey to index }
    // sortedBy es estable: las que empatan (las nuevas) mantienen su orden relativo.
    return sortedBy { position[it.appKey] ?: Int.MAX_VALUE }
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
    /** Id de la carátula; se descarga de `http://PC/assets/{id}`. null si no tiene. */
    val artworkId: String? = null,
    /** Icono instalado en Windows, disponible en el mismo endpoint de imágenes. */
    val appIconId: String? = null,
) {
    /**
     * Nombre corto de la app, válido como filtro "source" para media.* y audio.*:
     * - "SpotifyAB.SpotifyMusic_zpdnekdrzrea0!Spotify" → "spotify" (apps de la Tienda: tras el "!");
     * - "Brave" → "brave";
     * - "vlc.exe" → "vlc".
     */
    val appKey: String
        get() = sourceApp.substringAfterLast('!').lowercase().removeSuffix(".exe")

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
