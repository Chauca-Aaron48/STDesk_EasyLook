package io.github.chaucaaaron48.stdesk.data.protocol

/** Nombre del argumento de las acciones media.* y audio.* que indica la app (ver PROTOCOL.md). */
const val SOURCE_ARGUMENT = "source"

/** Acciones de media que envía la app. */
object MediaActions {
    const val PLAY_PAUSE = "media.playPause"
    const val NEXT = "media.next"
    const val PREVIOUS = "media.previous"
}

/** Acciones de audio que envía la app. */
object AudioActions {
    const val SET_VOLUME = "audio.setVolume"
    const val TOGGLE_MUTE = "audio.toggleMute"

    /** Argumento de [SET_VOLUME]: nivel de 0 a 100. */
    const val LEVEL_ARGUMENT = "level"
}

/** Acciones de Discord que envía la app. */
object DiscordActions {
    const val TOGGLE_MUTE = "discord.toggleMute"
    const val TOGGLE_DEAF = "discord.toggleDeaf"

    /** Volumen de una persona de la llamada: argumentos [USER_ID_ARGUMENT] y [VOLUME_ARGUMENT]. */
    const val SET_USER_VOLUME = "discord.setUserVolume"

    /** Volumen de tu micrófono: argumento [VOLUME_ARGUMENT], de 0 a [MAX_INPUT_VOLUME]. */
    const val SET_INPUT_VOLUME = "discord.setInputVolume"

    /** Sale del canal de voz (si compartías pantalla, también se corta). */
    const val LEAVE_CHANNEL = "discord.leaveChannel"

    /** Vuelve a pedir la autorización en Discord tras rechazarla. */
    const val RETRY = "discord.retry"

    const val USER_ID_ARGUMENT = "userId"

    /** Argumento de [SET_USER_VOLUME]: de 0 a [MAX_USER_VOLUME]. */
    const val VOLUME_ARGUMENT = "volume"

    const val MAX_USER_VOLUME = 200

    const val MAX_INPUT_VOLUME = 100
}
