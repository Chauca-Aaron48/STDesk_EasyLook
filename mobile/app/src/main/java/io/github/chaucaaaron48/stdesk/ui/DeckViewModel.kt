package io.github.chaucaaaron48.stdesk.ui

import androidx.lifecycle.ViewModel
import androidx.lifecycle.viewModelScope
import dagger.hilt.android.lifecycle.HiltViewModel
import io.github.chaucaaaron48.stdesk.data.DeckRepository
import io.github.chaucaaaron48.stdesk.data.DeckState
import io.github.chaucaaaron48.stdesk.data.connection.ConnectionState
import io.github.chaucaaaron48.stdesk.data.artwork.ArtworkLoader
import io.github.chaucaaaron48.stdesk.data.pairing.DeviceNameProvider
import io.github.chaucaaaron48.stdesk.data.pairing.PairingClient
import io.github.chaucaaaron48.stdesk.data.pairing.PairingException
import io.github.chaucaaaron48.stdesk.data.pairing.PairingInvite
import io.github.chaucaaaron48.stdesk.data.pairing.PairingStore
import io.github.chaucaaaron48.stdesk.data.settings.AppOrderStore
import io.github.chaucaaaron48.stdesk.data.video.VideoStreamClient
import javax.inject.Inject
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.SharingStarted
import kotlinx.coroutines.flow.StateFlow
import kotlinx.coroutines.flow.asStateFlow
import kotlinx.coroutines.flow.combine
import kotlinx.coroutines.flow.stateIn
import kotlinx.coroutines.flow.update
import kotlinx.coroutines.launch
import kotlinx.serialization.json.JsonObject

/** Todo lo que necesitan dibujar las pantallas, en un único objeto inmutable. */
data class DeckUiState(
    val connection: ConnectionState = ConnectionState.Disconnected(),
    val deck: DeckState = DeckState(),
) {
    /** Se muestra el deck mientras haya conexión o se esté intentando; si no, la pantalla de conexión. */
    val isDeckVisible: Boolean
        get() = connection !is ConnectionState.Disconnected
}

/**
 * Emparejamiento con el PC, para la pantalla de conexión.
 *
 * @property isPaired el móvil ya tiene el token de un PC: basta con conectar.
 * @property isPairing se está hablando con el PC para emparejar (botón ocupado).
 * @property error por qué falló el último intento de emparejar, si falló.
 */
data class PairingUiState(
    val isPaired: Boolean = false,
    val isPairing: Boolean = false,
    val error: String? = null,
)

/**
 * ViewModel (patrón MVVM): prepara el estado para la UI y recibe sus eventos.
 *
 * Las pantallas (Composables) solo dibujan [uiState] y llaman a métodos como
 * [connect] o [invoke]; no saben nada de sockets ni de JSON. A cambio, el ViewModel
 * no sabe nada de botones ni colores. Además, sobrevive a la rotación de pantalla.
 *
 * @HiltViewModel: Hilt lo crea inyectando el repositorio, el emparejamiento y las preferencias.
 */
@HiltViewModel
class DeckViewModel @Inject constructor(
    private val repository: DeckRepository,
    private val pairingStore: PairingStore,
    private val pairingClient: PairingClient,
    private val deviceNameProvider: DeviceNameProvider,
    private val appOrderStore: AppOrderStore,
    /** Descarga las carátulas; la UI lo usa directamente porque cada tarjeta pide la suya. */
    val artworkLoader: ArtworkLoader,
    /** Recibe el vídeo de la ventana flotante; lo usa directamente el reproductor. */
    val videoStreamClient: VideoStreamClient,
) : ViewModel() {

    /**
     * Une el estado de la conexión y el del deck en un solo flujo.
     *
     * `stateIn(WhileSubscribed(5_000))`: solo trabaja mientras alguna pantalla lo
     * observa, y espera 5 s antes de parar (así una rotación de pantalla, que
     * dura menos, no lo reinicia).
     */
    val uiState: StateFlow<DeckUiState> =
        combine(repository.connectionState, repository.deck) { connection, deck ->
            DeckUiState(connection, deck)
        }.stateIn(
            scope = viewModelScope,
            started = SharingStarted.WhileSubscribed(5_000),
            initialValue = DeckUiState(repository.connectionState.value, repository.deck.value),
        )

    private val _lastAddress = MutableStateFlow(pairingStore.load()?.address.orEmpty())

    /** Dirección del PC emparejado ("IP:puerto"), para rellenar el campo de la pantalla de conexión. */
    val lastAddress: StateFlow<String> = _lastAddress.asStateFlow()

    private val _pairing = MutableStateFlow(PairingUiState(isPaired = pairingStore.load() != null))
    val pairing: StateFlow<PairingUiState> = _pairing.asStateFlow()

    init {
        // Al abrir la app, reconecta sola con el PC emparejado. La dirección guardada se valida
        // otra vez: una versión anterior pudo guardar una no válida, y conectar con ella fallaría
        // en cada arranque.
        val saved = pairingStore.load()
        if (saved != null) {
            val address = DeckRepository.normalizeAddress(saved.address)
            if (address == null) {
                _pairing.update { it.copy(error = INVALID_SAVED_ADDRESS) }
            } else {
                if (address != saved.address) pairingStore.save(saved.copy(address = address))
                _lastAddress.value = address
                if (repository.connectionState.value is ConnectionState.Disconnected) repository.connect(address)
            }
        }
    }

    /**
     * Conecta con el PC emparejado en otra dirección (p. ej. porque el router le dio otra IP).
     * La huella y el token no cambian, así que sigue siendo el mismo PC.
     */
    fun connect(address: String) {
        val trimmed = address.trim()
        if (trimmed.isEmpty()) return

        val server = pairingStore.load()
        if (server == null) {
            _pairing.update { it.copy(error = "Primero escanea el QR que muestra el PC.") }
            return
        }

        // Se valida antes de guardar: una dirección no válida no debe quedarse para el próximo arranque.
        val normalized = DeckRepository.normalizeAddress(trimmed)
        if (normalized == null) {
            _pairing.update { it.copy(error = INVALID_ADDRESS) }
            return
        }

        pairingStore.save(server.copy(address = normalized))
        _lastAddress.value = normalized
        _pairing.update { it.copy(error = null) }
        repository.connect(normalized)
    }

    /**
     * Empareja con el PC del enlace del QR (escaneado o pegado) y conecta. Sustituye al
     * emparejamiento anterior, si lo había.
     */
    fun pair(link: String) {
        if (_pairing.value.isPairing) return

        val invite = PairingInvite.parse(link)
        if (invite == null) {
            _pairing.update { it.copy(error = "Ese QR no es de STDesk. Escanea el que muestra la consola del PC.") }
            return
        }

        repository.disconnect()
        _pairing.update { it.copy(isPairing = true, error = null) }
        viewModelScope.launch {
            try {
                val server = pairingClient.pair(invite, deviceNameProvider.name())
                pairingStore.save(server)
                _lastAddress.value = server.address
                _pairing.value = PairingUiState(isPaired = true)
                repository.connect(server.address)
            } catch (exception: PairingException) {
                _pairing.update { it.copy(isPairing = false, error = exception.message) }
            }
        }
    }

    /** Un error de la UI al emparejar (el escáner no abrió, el portapapeles estaba vacío...). */
    fun showPairingError(message: String) {
        _pairing.update { it.copy(error = message) }
    }

    /** Reconecta ya con la última dirección (p. ej. justo después de conceder el permiso de red). */
    fun reconnectNow() {
        val address = DeckRepository.normalizeAddress(_lastAddress.value) ?: return
        repository.connect(address)
    }

    fun disconnect() = repository.disconnect()

    fun invoke(action: String, args: JsonObject?) {
        repository.invoke(action, args)
    }

    fun clearError() = repository.clearError()

    private val _appOrder = MutableStateFlow(appOrderStore.load())

    /** Orden de las apps en el dock y el carrusel (appKey), tal como lo dejó el usuario. */
    val appOrder: StateFlow<List<String>> = _appOrder.asStateFlow()

    /**
     * Guarda el nuevo orden de las apps que se ven ahora en el dock. Las apps guardadas que
     * no suenan en este momento se conservan al final, para cuando vuelvan a sonar.
     */
    fun reorderApps(visibleOrder: List<String>) {
        val order = visibleOrder + _appOrder.value.filter { it !in visibleOrder }
        appOrderStore.save(order)
        _appOrder.value = order
    }

    private companion object {
        const val INVALID_ADDRESS =
            "Dirección no válida. Escribe solo la IP del PC, p. ej. 192.168.1.20 o 192.168.1.20:8765."
        const val INVALID_SAVED_ADDRESS =
            "La dirección guardada del PC no es válida. Escribe su IP, p. ej. 192.168.1.20."
    }
}
