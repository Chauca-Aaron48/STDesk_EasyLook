package io.github.chaucaaaron48.stdesk.data.protocol

import java.io.File
import kotlinx.serialization.json.buildJsonObject
import kotlinx.serialization.json.put
import org.junit.Assert.assertEquals
import org.junit.Assert.assertNull
import org.junit.Assert.assertTrue
import org.junit.Test

/**
 * Tests del contrato con el servidor: comprueban que la app escribe y lee los
 * mensajes exactamente como los describe protocol/PROTOCOL.md.
 *
 * Convención de JUnit en Kotlin: el nombre del test entre `backticks` puede ser
 * una frase, para que el informe de resultados se lea solo.
 */
class ProtocolCodecTest {

    // ── Teléfono → PC ────────────────────────────────────────────────────────

    @Test
    fun `invoke incluye el type y omite los campos null`() {
        val text = ProtocolCodec.encode(InvokeMessage(action = "media.next"))

        assertEquals("""{"type":"invoke","action":"media.next"}""", text)
    }

    @Test
    fun `invoke con requestId y argumentos los escribe`() {
        val message = InvokeMessage(
            action = "audio.setVolume",
            args = buildJsonObject { put("level", 60) },
            requestId = "42",
        )

        val text = ProtocolCodec.encode(message)

        assertEquals(
            """{"type":"invoke","action":"audio.setVolume","args":{"level":60},"requestId":"42"}""",
            text,
        )
    }

    // ── PC → Teléfono ────────────────────────────────────────────────────────

    @Test
    fun `lee hello con su catalogo de integraciones`() {
        val text = """
            {"type":"hello","protocolVersion":1,"serverName":"STDesk","integrations":[
              {"id":"media","displayName":"Media","actions":[{"id":"media.next","description":"Next track"}]}
            ]}
        """

        val message = ProtocolCodec.decode(text)

        val hello = message as HelloMessage
        assertEquals(ProtocolCodec.PROTOCOL_VERSION, hello.protocolVersion)
        assertEquals("media.next", hello.integrations.single().actions.single().id)
    }

    @Test
    fun `lee el layout real del servidor`() {
        // Los tests unitarios se ejecutan con mobile/app como carpeta de trabajo.
        val layoutFile = File("../../server/src/STDesk.Server/layout.json")
        val text = """{"type":"layout","layout":${layoutFile.readText()}}"""

        val layout = (ProtocolCodec.decode(text) as LayoutMessage).layout

        assertEquals(4, layout.columns)

        // Cada tarjeta de canción apunta a su app...
        val cards = layout.widgets.filterIsInstance<NowPlayingWidget>()
        assertEquals(setOf("spotify", "brave"), cards.mapNotNull { it.source }.toSet())
        assertTrue(cards.all { it.state == Topics.MEDIA_NOW_PLAYING }) // respaldo para apps antiguas

        // ...y sus botones envían la app en los argumentos.
        val playPause = layout.widgets.single { it.id == "spotifyPlayPause" } as ButtonWidget
        assertEquals("media.playPause", playPause.action)
        assertEquals("spotify", playPause.source)
        assertEquals(1, playPause.columnSpan) // valor por defecto: no viene en el JSON

        // Cada app tiene además su barra de volumen.
        val volumes = layout.widgets.filterIsInstance<VolumeWidget>()
        assertEquals(setOf("spotify", "brave"), volumes.map { it.source }.toSet())
        assertTrue(volumes.all { it.rowSpan == 2 })
    }

    @Test
    fun `un boton sin args no tiene source`() {
        val text = """
            {"type":"layout","layout":{"columns":1,"rows":1,"widgets":[
              {"id":"mute","type":"button","label":"Mute","action":"audio.toggleMute","column":0,"row":0}
            ]}}
        """

        val button = (ProtocolCodec.decode(text) as LayoutMessage).layout.widgets.single() as ButtonWidget

        assertNull(button.args)
        assertNull(button.source)
    }

    @Test
    fun `lee media sessions y busca la app como el servidor`() {
        val text = """
            {"type":"state","topic":"media.sessions","data":{"sessions":[
              {"sourceApp":"Brave","title":"Ventana 1","isPlaying":false,"isCurrent":false},
              {"sourceApp":"SpotifyAB.SpotifyMusic_zpdnekdrzrea0!Spotify","title":"Song","isPlaying":true,"isCurrent":false},
              {"sourceApp":"Brave","title":"Ventana 2","isPlaying":true,"isCurrent":true}
            ]}}
        """

        val state = ProtocolCodec.decode(text) as StateMessage
        val sessions = ProtocolCodec.decodeMediaSessions(state.data)!!

        assertEquals(Topics.MEDIA_SESSIONS, state.topic)
        assertEquals("Song", sessions.find("SPOTIFY")?.title) // sin distinguir mayúsculas
        assertEquals("Ventana 2", sessions.find("brave")?.title) // prefiere la actual
        assertNull(sessions.find("vlc"))
    }

    @Test
    fun `ignora un widget volume sin source`() {
        val text = """
            {"type":"layout","layout":{"columns":1,"rows":1,"widgets":[
              {"id":"volume","type":"volume","column":0,"row":0}
            ]}}
        """

        assertTrue((ProtocolCodec.decode(text) as LayoutMessage).layout.widgets.isEmpty())
    }

    @Test
    fun `lee audio sessions y busca la app como el servidor`() {
        val text = """
            {"type":"state","topic":"audio.sessions","data":{"sessions":[
              {"app":"BraveUpdate","level":100,"isMuted":false},
              {"app":"brave","level":80,"isMuted":true},
              {"app":"Spotify","level":45,"isMuted":false}
            ]}}
        """

        val state = ProtocolCodec.decode(text) as StateMessage
        val sessions = ProtocolCodec.decodeAudioSessions(state.data)!!

        assertEquals(Topics.AUDIO_SESSIONS, state.topic)
        assertEquals(AudioSession(app = "Spotify", level = 45, isMuted = false), sessions.find("spotify"))
        assertEquals("brave", sessions.find("BRAVE")?.app) // prefiere el nombre exacto
        assertNull(sessions.find("vlc"))
    }

    @Test
    fun `ignora widgets de tipo desconocido sin perder el resto`() {
        val text = """
            {"type":"layout","layout":{"columns":2,"rows":1,"widgets":[
              {"id":"futuro","type":"todoist","column":0,"row":0},
              {"id":"next","type":"button","label":"Next","action":"media.next","column":1,"row":0}
            ]}}
        """

        val layout = (ProtocolCodec.decode(text) as LayoutMessage).layout

        assertEquals(listOf("next"), layout.widgets.map { it.id })
    }

    @Test
    fun `lee el estado nowPlaying aunque traiga campos nuevos`() {
        val text = """
            {"type":"state","topic":"media.nowPlaying","data":{
              "hasSession":true,"title":"Ain't In LA","artist":"Beachcrimes",
              "isPlaying":true,"campoDelFuturo":123
            }}
        """

        val state = ProtocolCodec.decode(text) as StateMessage
        val nowPlaying = ProtocolCodec.decodeNowPlaying(state.data)

        assertEquals(Topics.MEDIA_NOW_PLAYING, state.topic)
        assertEquals(
            NowPlaying(hasSession = true, title = "Ain't In LA", artist = "Beachcrimes", isPlaying = true),
            nowPlaying,
        )
    }

    @Test
    fun `lee un result con error`() {
        val text = """{"type":"result","requestId":"42","ok":false,"error":"Unknown action 'media.foo'."}"""

        val result = ProtocolCodec.decode(text)

        assertEquals(ResultMessage(requestId = "42", ok = false, error = "Unknown action 'media.foo'."), result)
    }

    @Test
    fun `devuelve null con un type desconocido`() {
        assertNull(ProtocolCodec.decode("""{"type":"mensajeDelFuturo","x":1}"""))
    }

    @Test
    fun `devuelve null con JSON mal formado`() {
        assertNull(ProtocolCodec.decode("""{"type":"hello",""""))
        assertNull(ProtocolCodec.decode("""[1,2,3]"""))
    }
}
