package io.github.chaucaaaron48.stdesk.data.protocol

import org.junit.Assert.assertEquals
import org.junit.Test

/** Tests de cómo la app agrupa las sesiones de media en tarjetas. */
class MediaSessionsTest {

    @Test
    fun `appKey saca un nombre corto valido como source`() {
        assertEquals("spotify", MediaSession(sourceApp = "SpotifyAB.SpotifyMusic_zpdnekdrzrea0!Spotify").appKey)
        assertEquals("brave", MediaSession(sourceApp = "Brave").appKey)
        assertEquals("vlc", MediaSession(sourceApp = "VLC.EXE").appKey)
    }

    @Test
    fun `byApp deja una tarjeta por app y elige la sesion actual`() {
        val sessions = MediaSessions(
            listOf(
                MediaSession(sourceApp = "Brave", title = "Ventana 1"),
                MediaSession(sourceApp = "SpotifyAB.SpotifyMusic_zpdnekdrzrea0!Spotify", title = "Song"),
                MediaSession(sourceApp = "Brave", title = "Ventana 2", isCurrent = true),
            ),
        )

        val cards = sessions.byApp()

        // Mismo orden de llegada; de Brave queda la actual, igual que elegiría el servidor.
        assertEquals(listOf("brave", "spotify"), cards.map { it.appKey })
        assertEquals("Ventana 2", cards.first().title)
    }

    @Test
    fun `byApp sin sesion actual elige la primera de la app`() {
        val sessions = MediaSessions(
            listOf(
                MediaSession(sourceApp = "Brave", title = "Ventana 1"),
                MediaSession(sourceApp = "Brave", title = "Ventana 2", isPlaying = true),
            ),
        )

        assertEquals("Ventana 1", sessions.byApp().single().title)
    }

    @Test
    fun `sortedByOrder sigue el orden del dock y deja las apps nuevas al final`() {
        val sessions = listOf(
            MediaSession(sourceApp = "VLC.EXE"),
            MediaSession(sourceApp = "Brave"),
            MediaSession(sourceApp = "Chrome"),
            MediaSession(sourceApp = "SpotifyAB.SpotifyMusic_zpdnekdrzrea0!Spotify"),
        )

        // El usuario puso brave delante de spotify; vlc y chrome nunca se reordenaron.
        val sorted = sessions.sortedByOrder(listOf("brave", "spotify"))

        assertEquals(listOf("brave", "spotify", "vlc", "chrome"), sorted.map { it.appKey })
    }

    @Test
    fun `lee el id de la caratula de cada sesion`() {
        val text = """
            {"type":"state","topic":"media.sessions","data":{"sessions":[
              {"sourceApp":"Spotify","title":"Song","isPlaying":true,"isCurrent":true,"artworkId":"0123abcd"},
              {"sourceApp":"Brave","title":"Video","isPlaying":false,"isCurrent":false}
            ]}}
        """

        val state = ProtocolCodec.decode(text) as StateMessage
        val sessions = ProtocolCodec.decodeMediaSessions(state.data)!!.sessions

        assertEquals("0123abcd", sessions[0].artworkId)
        assertEquals(null, sessions[1].artworkId)
    }
}
