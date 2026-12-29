package io.github.chaucaaaron48.stdesk.ui.home

import io.github.chaucaaaron48.stdesk.data.protocol.DiscordVoice
import io.github.chaucaaaron48.stdesk.data.protocol.MediaSession
import io.github.chaucaaaron48.stdesk.data.protocol.sortedByOrder

/**
 * Una tarjeta del carrusel (y su logo en el dock). Cada tipo de app tiene la suya: las que
 * reproducen algo muestran la canción; Discord, la llamada.
 *
 * `sealed interface`: el compilador conoce todos los tipos posibles, así un `when` sobre
 * ellos no necesita `else` (como un std::variant de C++).
 */
sealed interface HomeItem {
    /** Nombre corto de la app ("spotify", "discord"): clave de la tarjeta y del orden del dock. */
    val appKey: String

    val appIconId: String?

    data class Media(val session: MediaSession) : HomeItem {
        override val appKey: String get() = session.appKey
        override val appIconId: String? get() = session.appIconId
    }

    data class Discord(val voice: DiscordVoice) : HomeItem {
        override val appKey: String get() = DiscordVoice.APP_KEY
        override val appIconId: String? get() = voice.appIconId
    }
}

/**
 * Tarjetas a mostrar, en el orden del dock ([order]). Discord aparece mientras está abierto en
 * el PC; si además reproduce algo (raro), se queda solo su tarjeta de llamada.
 */
fun homeItems(sessions: List<MediaSession>, discord: DiscordVoice?, order: List<String>): List<HomeItem> {
    val discordItem = discord?.takeIf { it.isAvailable }?.let { HomeItem.Discord(it) }
    val media = sessions
        .filter { discordItem == null || it.appKey != DiscordVoice.APP_KEY }
        .map { HomeItem.Media(it) }
    return (media + listOfNotNull(discordItem)).sortedByOrder(order) { it.appKey }
}
