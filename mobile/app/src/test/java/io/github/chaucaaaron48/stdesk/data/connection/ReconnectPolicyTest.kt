package io.github.chaucaaaron48.stdesk.data.connection

import org.junit.Assert.assertEquals
import org.junit.Test

class ReconnectPolicyTest {

    private val policy = ReconnectPolicy(initialDelayMillis = 1_000, maxDelayMillis = 15_000)

    @Test
    fun `la espera se duplica en cada intento`() {
        val delays = (1..4).map { attempt -> policy.delayFor(attempt) }

        assertEquals(listOf(1_000L, 2_000L, 4_000L, 8_000L), delays)
    }

    @Test
    fun `la espera nunca supera el maximo aunque haya muchos intentos`() {
        assertEquals(15_000L, policy.delayFor(5))
        assertEquals(15_000L, policy.delayFor(1_000))
    }
}
