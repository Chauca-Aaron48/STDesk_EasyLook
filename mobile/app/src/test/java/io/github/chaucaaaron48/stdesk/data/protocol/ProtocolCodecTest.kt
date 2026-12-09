package io.github.chaucaaaron48.stdesk.data.protocol

import kotlinx.serialization.json.buildJsonObject
import kotlinx.serialization.json.put
import org.junit.Assert.assertEquals
import org.junit.Assert.assertNull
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
    fun `ignora el layout de un servidor antiguo`() {
        val text = """{"type":"layout","layout":{"columns":4,"rows":3,"widgets":[]}}"""

        assertNull(ProtocolCodec.decode(text))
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
