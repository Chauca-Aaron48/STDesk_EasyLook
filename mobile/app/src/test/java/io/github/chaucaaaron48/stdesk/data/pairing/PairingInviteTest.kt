package io.github.chaucaaaron48.stdesk.data.pairing

import org.junit.Assert.assertEquals
import org.junit.Assert.assertNull
import org.junit.Test

class PairingInviteTest {

    @Test
    fun `lee el enlace que muestra el servidor`() {
        val invite = PairingInvite.parse("stdesk://pair?v=1&h=192.168.1.20,10.0.0.5&p=8765&c=$CODE&fp=$FINGERPRINT")

        assertEquals(PairingInvite(listOf("192.168.1.20", "10.0.0.5"), 8765, CODE, FINGERPRINT), invite)
    }

    @Test
    fun `ignora espacios alrededor del enlace`() {
        val invite = PairingInvite.parse("  stdesk://pair?v=1&h=192.168.1.20&p=8765&c=$CODE&fp=$FINGERPRINT\n")

        assertEquals(listOf("192.168.1.20"), invite?.hosts)
    }

    @Test
    fun `rechaza QR que no son de STDesk`() {
        assertNull(PairingInvite.parse("https://example.com/pair?v=1&h=1.2.3.4&p=1&c=$CODE&fp=$FINGERPRINT"))
        assertNull(PairingInvite.parse("WIFI:S:MiRed;T:WPA;P:clave;;"))
        assertNull(PairingInvite.parse("stdesk://otra-cosa?v=1&h=1.2.3.4&p=8765&c=$CODE&fp=$FINGERPRINT"))
        assertNull(PairingInvite.parse(""))
    }

    @Test
    fun `rechaza otra version del formato`() {
        assertNull(PairingInvite.parse("stdesk://pair?v=2&h=192.168.1.20&p=8765&c=$CODE&fp=$FINGERPRINT"))
        assertNull(PairingInvite.parse("stdesk://pair?h=192.168.1.20&p=8765&c=$CODE&fp=$FINGERPRINT"))
    }

    @Test
    fun `rechaza enlaces incompletos o manipulados`() {
        // Sin IP, puerto fuera de rango, sin código, huella corta o con caracteres raros.
        assertNull(PairingInvite.parse("stdesk://pair?v=1&h=&p=8765&c=$CODE&fp=$FINGERPRINT"))
        assertNull(PairingInvite.parse("stdesk://pair?v=1&h=192.168.1.20&p=99999&c=$CODE&fp=$FINGERPRINT"))
        assertNull(PairingInvite.parse("stdesk://pair?v=1&h=192.168.1.20&p=8765&c=&fp=$FINGERPRINT"))
        assertNull(PairingInvite.parse("stdesk://pair?v=1&h=192.168.1.20&p=8765&c=$CODE&fp=corta"))
        assertNull(PairingInvite.parse("stdesk://pair?v=1&h=192.168.1.20&p=8765&c=a%2Fb&fp=$FINGERPRINT"))
        assertNull(PairingInvite.parse("stdesk://pair?v=1&h=evil.com/x&p=8765&c=$CODE&fp=$FINGERPRINT"))
    }

    private companion object {
        const val CODE = "9YRpCmwoBllxnTVbcFSgfA"
        const val FINGERPRINT = "v6zYhO3UJ4PlU7nPzZYUCJ16P5dsrps0qbLNUbBXRrg"
    }
}
