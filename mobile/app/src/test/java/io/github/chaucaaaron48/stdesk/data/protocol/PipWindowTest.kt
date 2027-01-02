package io.github.chaucaaaron48.stdesk.data.protocol

import io.github.chaucaaaron48.stdesk.data.video.VideoStreamClient
import org.junit.Assert.assertEquals
import org.junit.Assert.assertFalse
import org.junit.Assert.assertThrows
import org.junit.Test

class PipWindowTest {

    @Test
    fun `lee el estado de la ventana flotante`() {
        val text = """
            {"type":"state","topic":"pip.window","data":{
              "isOpen":true,"sourceApp":"brave","title":"Imagen en imagen","width":480,"height":270
            }}
        """

        val state = ProtocolCodec.decode(text) as StateMessage
        val pip = ProtocolCodec.decodePipWindow(state.data)

        assertEquals(Topics.PIP_WINDOW, state.topic)
        assertEquals(PipWindow(isOpen = true, sourceApp = "brave", title = "Imagen en imagen", width = 480, height = 270), pip)
    }

    @Test
    fun `una ventana cerrada llega sin datos`() {
        val state = ProtocolCodec.decode("""{"type":"state","topic":"pip.window","data":{"isOpen":false}}""") as StateMessage

        assertFalse(ProtocolCodec.decodePipWindow(state.data)!!.isOpen)
    }

    @Test
    fun `la direccion del video sale de la del PC`() {
        assertEquals("wss://192.168.1.20:8765/video/pip", VideoStreamClient.videoUrlOf("https://192.168.1.20:8765", VideoSources.PIP))
        assertEquals("wss://pc.local/video/pip", VideoStreamClient.videoUrlOf("https://pc.local/", VideoSources.PIP))
    }

    @Test
    fun `el video sin cifrar se rechaza`() {
        assertThrows(IllegalArgumentException::class.java) {
            VideoStreamClient.videoUrlOf("http://192.168.1.20:8765", VideoSources.PIP)
        }
    }
}
