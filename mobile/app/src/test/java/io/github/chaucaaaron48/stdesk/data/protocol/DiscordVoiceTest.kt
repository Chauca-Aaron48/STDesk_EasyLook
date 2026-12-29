package io.github.chaucaaaron48.stdesk.data.protocol

import io.github.chaucaaaron48.stdesk.ui.home.HomeItem
import io.github.chaucaaaron48.stdesk.ui.home.homeItems
import org.junit.Assert.assertEquals
import org.junit.Assert.assertFalse
import org.junit.Assert.assertTrue
import org.junit.Test

class DiscordVoiceTest {

    @Test
    fun `lee el estado de la llamada de Discord`() {
        val text = """
            {"type":"state","topic":"discord.voice","data":{
              "status":"connected","isMuted":true,"isDeafened":false,
              "channel":{"id":"c1","name":"General"},
              "members":[
                {"id":"me","name":"aaron","volume":100,"isSpeaking":false,"isMuted":true,"isDeafened":false,"isSelf":true},
                {"id":"u2","name":"Zoe","volume":150,"isSpeaking":true,"isMuted":false,"isDeafened":false,"isSelf":false,"avatarId":"foto2"}
              ],
              "appIconId":"abc",
              "inputVolume":80,"connectionState":"connected","ping":42
            }}
        """

        val state = ProtocolCodec.decode(text) as StateMessage
        val voice = ProtocolCodec.decodeDiscordVoice(state.data)!!

        assertEquals(Topics.DISCORD_VOICE, state.topic)
        assertTrue(voice.isConnected)
        assertTrue(voice.isMuted)
        assertEquals(DiscordChannel("c1", "General"), voice.channel)
        assertEquals(DiscordMember("u2", "Zoe", volume = 150, isSpeaking = true, avatarId = "foto2"), voice.members[1])
        // Sin foto de perfil: se muestra la inicial.
        assertEquals(null, voice.members[0].avatarId)
        assertEquals("abc", voice.appIconId)
        assertEquals(80, voice.inputVolume)
        assertEquals(DiscordConnectionState.CONNECTED, voice.connectionState)
        assertEquals(42, voice.ping)
    }

    @Test
    fun `sin configurar o con Discord cerrado no hay nada que mostrar`() {
        val notConfigured = ProtocolCodec.decode("""{"type":"state","topic":"discord.voice","data":{"status":"notConfigured"}}""")
        val closed = ProtocolCodec.decode("""{"type":"state","topic":"discord.voice","data":{"status":"discordClosed"}}""")
        val waiting = ProtocolCodec.decode("""{"type":"state","topic":"discord.voice","data":{"status":"waitingAuthorization"}}""")

        assertFalse(ProtocolCodec.decodeDiscordVoice((notConfigured as StateMessage).data)!!.isAvailable)
        assertFalse(ProtocolCodec.decodeDiscordVoice((closed as StateMessage).data)!!.isAvailable)
        assertTrue(ProtocolCodec.decodeDiscordVoice((waiting as StateMessage).data)!!.isAvailable)
    }

    @Test
    fun `la tarjeta de Discord sigue el orden del dock`() {
        val spotify = MediaSession(sourceApp = "Spotify")
        val brave = MediaSession(sourceApp = "Brave")
        val discord = DiscordVoice(status = DiscordStatus.CONNECTED)

        val items = homeItems(listOf(spotify, brave), discord, order = listOf("brave", "discord"))

        assertEquals(listOf("brave", "discord", "spotify"), items.map { it.appKey })
    }

    @Test
    fun `sin Discord abierto solo salen las apps que suenan`() {
        val items = homeItems(
            listOf(MediaSession(sourceApp = "Spotify")),
            DiscordVoice(status = DiscordStatus.DISCORD_CLOSED),
            order = emptyList(),
        )

        assertEquals(listOf("spotify"), items.map { it.appKey })
    }

    @Test
    fun `si Discord tambien reproduce algo queda una sola tarjeta, la de la llamada`() {
        val items = homeItems(
            listOf(MediaSession(sourceApp = "Discord")),
            DiscordVoice(status = DiscordStatus.CONNECTED),
            order = emptyList(),
        )

        assertTrue(items.single() is HomeItem.Discord)
    }
}
