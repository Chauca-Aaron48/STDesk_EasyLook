package io.github.chaucaaaron48.stdesk.ui

import io.github.chaucaaaron48.stdesk.data.DeckRepository
import io.github.chaucaaaron48.stdesk.data.FakeDeckConnection
import io.github.chaucaaaron48.stdesk.data.protocol.InvokeMessage
import io.github.chaucaaaron48.stdesk.data.settings.AddressStore
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.ExperimentalCoroutinesApi
import kotlinx.coroutines.test.TestScope
import kotlinx.coroutines.test.UnconfinedTestDispatcher
import kotlinx.coroutines.test.resetMain
import kotlinx.coroutines.test.runTest
import kotlinx.coroutines.test.setMain
import kotlinx.serialization.json.buildJsonObject
import kotlinx.serialization.json.put
import org.junit.After
import org.junit.Assert.assertEquals
import org.junit.Assert.assertTrue
import org.junit.Before
import org.junit.Test

@OptIn(ExperimentalCoroutinesApi::class)
class DeckViewModelTest {

    /** Almacén en memoria en lugar de SharedPreferences (que necesita Android). */
    private class InMemoryAddressStore(var saved: String = "") : AddressStore {
        override fun load() = saved
        override fun save(address: String) {
            saved = address
        }
    }

    private val dispatcher = UnconfinedTestDispatcher()
    private val connection = FakeDeckConnection()

    // Los ViewModels usan el hilo principal de Android (Dispatchers.Main), que no
    // existe en los tests del PC: se sustituye por un dispatcher de pruebas.
    @Before
    fun setUp() = Dispatchers.setMain(dispatcher)

    @After
    fun tearDown() = Dispatchers.resetMain()

    private fun runViewModelTest(body: suspend TestScope.() -> Unit) = runTest(dispatcher) { body() }

    private fun TestScope.createViewModel(store: AddressStore) =
        DeckViewModel(DeckRepository(connection, backgroundScope), store)

    @Test
    fun `al abrir la app reconecta con la ultima direccion`() = runViewModelTest {
        createViewModel(InMemoryAddressStore(saved = "192.168.1.20"))

        assertEquals(listOf("ws://192.168.1.20:8765/ws"), connection.connectedUrls)
    }

    @Test
    fun `sin direccion guardada no intenta conectar`() = runViewModelTest {
        createViewModel(InMemoryAddressStore())

        assertTrue(connection.connectedUrls.isEmpty())
    }

    @Test
    fun `connect guarda la direccion y conecta`() = runViewModelTest {
        val store = InMemoryAddressStore()
        val viewModel = createViewModel(store)

        viewModel.connect(" 10.0.2.2 ")

        assertEquals("10.0.2.2", store.saved)
        assertEquals("10.0.2.2", viewModel.lastAddress.value)
        assertEquals(listOf("ws://10.0.2.2:8765/ws"), connection.connectedUrls)
    }

    @Test
    fun `connect ignora una direccion vacia`() = runViewModelTest {
        val viewModel = createViewModel(InMemoryAddressStore())

        viewModel.connect("   ")

        assertTrue(connection.connectedUrls.isEmpty())
    }

    @Test
    fun `invoke envia la accion al PC`() = runViewModelTest {
        val viewModel = createViewModel(InMemoryAddressStore())

        viewModel.invoke("media.next", args = null)

        assertEquals(listOf(InvokeMessage(action = "media.next")), connection.sent)
    }

    @Test
    fun `invoke envia los argumentos del boton`() = runViewModelTest {
        val viewModel = createViewModel(InMemoryAddressStore())
        val args = buildJsonObject { put("source", "spotify") }

        viewModel.invoke("media.next", args)

        assertEquals(listOf(InvokeMessage(action = "media.next", args = args)), connection.sent)
    }
}
