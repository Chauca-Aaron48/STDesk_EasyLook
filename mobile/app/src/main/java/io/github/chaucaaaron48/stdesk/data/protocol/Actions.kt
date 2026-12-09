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
