package io.github.chaucaaaron48.stdesk.ui

import io.github.chaucaaaron48.stdesk.data.DeckRepository
import io.github.chaucaaaron48.stdesk.data.FakeDeckConnection
import io.github.chaucaaaron48.stdesk.data.protocol.InvokeMessage
import io.github.chaucaaaron48.stdesk.data.artwork.ArtworkLoader
import io.github.chaucaaaron48.stdesk.data.video.VideoStreamClient
import io.github.chaucaaaron48.stdesk.data.pairing.InMemoryPairingStore
import io.github.chaucaaaron48.stdesk.data.pairing.PairedServer
import io.github.chaucaaaron48.stdesk.data.pairing.PairingClient
import io.github.chaucaaaron48.stdesk.data.pairing.PairingException
import io.github.chaucaaaron48.stdesk.data.pairing.PairingInvite
import io.github.chaucaaaron48.stdesk.data.pairing.PairingStore
import io.github.chaucaaaron48.stdesk.data.settings.AppOrderStore
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.ExperimentalCoroutinesApi
import kotlinx.coroutines.test.TestScope
import kotlinx.coroutines.test.UnconfinedTestDispatcher
import kotlinx.coroutines.test.resetMain
import kotlinx.coroutines.test.runTest
import kotlinx.coroutines.test.setMain
import kotlinx.serialization.json.buildJsonObject
import kotlinx.serialization.json.put
import okhttp3.OkHttpClient
import org.junit.After
import org.junit.Assert.assertEquals
import org.junit.Assert.assertFalse
import org.junit.Assert.assertNotNull
import org.junit.Assert.assertNull
import org.junit.Assert.assertTrue
import org.junit.Before
import org.junit.Test

@OptIn(ExperimentalCoroutinesApi::class)
class DeckViewModelTest {

    /** PC falso: devuelve [result] o falla con [error]; guarda el nombre de cada móvil que empareja. */
    private class FakePairingClient(
        private val result: PairedServer? = null,
        private val error: String? = null,
    ) : PairingClient {
        val deviceNames = mutableListOf<String>()

        override suspend fun pair(invite: PairingInvite, deviceName: String): PairedServer {
            deviceNames += deviceName
            return result ?: throw PairingException(error ?: "fallo")
        }
    }

    private class InMemoryAppOrderStore(var saved: List<String> = emptyList()) : AppOrderStore {
        override fun load() = saved
        override fun save(order: List<String>) {
            saved = order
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

    private fun TestScope.createViewModel(
        store: PairingStore,
        orderStore: AppOrderStore = InMemoryAppOrderStore(),
        pairingClient: PairingClient = FakePairingClient(),
    ) = DeckViewModel(
        DeckRepository(connection, backgroundScope),
        store,
        pairingClient,
        { "POCO F5 Pro" },
        orderStore,
        ArtworkLoader(OkHttpClient()),
        VideoStreamClient(OkHttpClient()),
    )

    @Test
    fun `al abrir la app reconecta con el PC emparejado`() = runViewModelTest {
        createViewModel(InMemoryPairingStore(PAIRED))

        assertEquals(listOf("wss://192.168.1.20:8765/ws"), connection.connectedUrls)
    }

    @Test
    fun `sin emparejar no intenta conectar`() = runViewModelTest {
        val viewModel = createViewModel(InMemoryPairingStore())

        assertTrue(connection.connectedUrls.isEmpty())
        assertFalse(viewModel.pairing.value.isPaired)
    }

    @Test
    fun `connect cambia la IP del PC emparejado y conserva el token`() = runViewModelTest {
        val store = InMemoryPairingStore(PAIRED)
        val viewModel = createViewModel(store)

        viewModel.connect(" 192.168.1.30 ")

        assertEquals(PAIRED.copy(address = "192.168.1.30:8765"), store.saved)
        assertEquals("192.168.1.30:8765", viewModel.lastAddress.value)
        assertEquals("wss://192.168.1.30:8765/ws", connection.connectedUrls.last())
    }

    @Test
    fun `connect sin emparejar pide escanear el QR`() = runViewModelTest {
        val viewModel = createViewModel(InMemoryPairingStore())

        viewModel.connect("192.168.1.20")

        assertTrue(connection.connectedUrls.isEmpty())
        assertNotNull(viewModel.pairing.value.error)
    }

    @Test
    fun `connect con una URL no la guarda, no conecta y muestra un error`() = runViewModelTest {
        val store = InMemoryPairingStore(PAIRED)
        val viewModel = createViewModel(store)

        viewModel.connect("http://192.168.1.30:8765")

        assertEquals(PAIRED, store.saved)
        assertEquals("192.168.1.20:8765", viewModel.lastAddress.value)
        assertEquals(1, connection.connectedUrls.size) // solo la reconexión al abrir
        assertNotNull(viewModel.pairing.value.error)
    }

    @Test
    fun `una direccion guardada no valida no reconecta al abrir y pide la IP`() = runViewModelTest {
        val viewModel = createViewModel(InMemoryPairingStore(PAIRED.copy(address = "http://192.168.1.20:8765")))

        viewModel.reconnectNow()

        assertTrue(connection.connectedUrls.isEmpty())
        assertNotNull(viewModel.pairing.value.error)
    }

    @Test
    fun `una direccion guardada sin puerto se repara al abrir`() = runViewModelTest {
        val store = InMemoryPairingStore(PAIRED.copy(address = "192.168.1.20"))

        createViewModel(store)

        assertEquals(PAIRED, store.saved)
        assertEquals(listOf("wss://192.168.1.20:8765/ws"), connection.connectedUrls)
    }

    @Test
    fun `connect ignora una direccion vacia`() = runViewModelTest {
        createViewModel(InMemoryPairingStore(PAIRED)).connect("   ")

        assertEquals(1, connection.connectedUrls.size) // solo la reconexión al abrir
    }

    @Test
    fun `pair guarda el emparejamiento y conecta`() = runViewModelTest {
        val store = InMemoryPairingStore()
        val pairingClient = FakePairingClient(result = PAIRED)
        val viewModel = createViewModel(store, pairingClient = pairingClient)

        viewModel.pair(LINK)

        assertEquals("POCO F5 Pro", pairingClient.deviceNames.single())
        assertEquals(PAIRED, store.saved)
        assertEquals(PairingUiState(isPaired = true), viewModel.pairing.value)
        assertEquals(listOf("wss://192.168.1.20:8765/ws"), connection.connectedUrls)
    }

    @Test
    fun `pair con un QR que no es de STDesk muestra un error sin llamar al PC`() = runViewModelTest {
        val pairingClient = FakePairingClient(result = PAIRED)
        val viewModel = createViewModel(InMemoryPairingStore(), pairingClient = pairingClient)

        viewModel.pair("https://example.com")

        assertTrue(pairingClient.deviceNames.isEmpty())
        assertNotNull(viewModel.pairing.value.error)
    }

    @Test
    fun `pair fallido muestra el motivo y no guarda nada`() = runViewModelTest {
        val store = InMemoryPairingStore()
        val viewModel = createViewModel(store, pairingClient = FakePairingClient(error = "El código caducó"))

        viewModel.pair(LINK)

        assertNull(store.saved)
        assertEquals(PairingUiState(isPaired = false, isPairing = false, error = "El código caducó"), viewModel.pairing.value)
        assertTrue(connection.connectedUrls.isEmpty())
    }

    @Test
    fun `invoke envia la accion al PC`() = runViewModelTest {
        val viewModel = createViewModel(InMemoryPairingStore())

        viewModel.invoke("media.next", args = null)

        assertEquals(listOf(InvokeMessage(action = "media.next")), connection.sent)
    }

    @Test
    fun `invoke envia los argumentos del boton`() = runViewModelTest {
        val viewModel = createViewModel(InMemoryPairingStore())
        val args = buildJsonObject { put("source", "spotify") }

        viewModel.invoke("media.next", args)

        assertEquals(listOf(InvokeMessage(action = "media.next", args = args)), connection.sent)
    }

    @Test
    fun `reorderApps guarda el orden y conserva las apps que no suenan`() = runViewModelTest {
        // Antes: spotify, vlc, brave. Ahora suenan spotify y brave, y se arrastra brave delante.
        val orderStore = InMemoryAppOrderStore(saved = listOf("spotify", "vlc", "brave"))
        val viewModel = createViewModel(InMemoryPairingStore(), orderStore)

        viewModel.reorderApps(listOf("brave", "spotify"))

        // vlc no suena, pero se recuerda (al final) para cuando vuelva.
        assertEquals(listOf("brave", "spotify", "vlc"), orderStore.saved)
        assertEquals(listOf("brave", "spotify", "vlc"), viewModel.appOrder.value)
    }

    private companion object {
        val PAIRED = PairedServer("192.168.1.20:8765", "v6zYhO3UJ4PlU7nPzZYUCJ16P5dsrps0qbLNUbBXRrg", "token")
        const val LINK =
            "stdesk://pair?v=1&h=192.168.1.20&p=8765&c=9YRpCmwoBllxnTVbcFSgfA&fp=v6zYhO3UJ4PlU7nPzZYUCJ16P5dsrps0qbLNUbBXRrg"
    }
}
