package io.github.chaucaaaron48.stdesk.ui

import androidx.lifecycle.ViewModel
import androidx.lifecycle.viewModelScope
import dagger.hilt.android.lifecycle.HiltViewModel
import io.github.chaucaaaron48.stdesk.data.DeckRepository
import io.github.chaucaaaron48.stdesk.data.DeckState
import io.github.chaucaaaron48.stdesk.data.connection.ConnectionState
import io.github.chaucaaaron48.stdesk.data.artwork.ArtworkLoader
import io.github.chaucaaaron48.stdesk.data.settings.AddressStore
import io.github.chaucaaaron48.stdesk.data.settings.AppOrderStore
import io.github.chaucaaaron48.stdesk.data.video.VideoStreamClient
import javax.inject.Inject
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.SharingStarted
import kotlinx.coroutines.flow.StateFlow
import kotlinx.coroutines.flow.asStateFlow
import kotlinx.coroutines.flow.combine
import kotlinx.coroutines.flow.stateIn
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
 * ViewModel (patrón MVVM): prepara el estado para la UI y recibe sus eventos.
 *
 * Las pantallas (Composables) solo dibujan [uiState] y llaman a métodos como
 * [connect] o [invoke]; no saben nada de sockets ni de JSON. A cambio, el ViewModel
 * no sabe nada de botones ni colores. Además, sobrevive a la rotación de pantalla.
 *
 * @HiltViewModel: Hilt lo crea inyectando el repositorio y el AddressStore.
 */
@HiltViewModel
class DeckViewModel @Inject constructor(
    private val repository: DeckRepository,
    private val addressStore: AddressStore,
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

    private val _lastAddress = MutableStateFlow(addressStore.load())

    /** Última dirección usada, para rellenar el campo de la pantalla de conexión. */
    val lastAddress: StateFlow<String> = _lastAddress.asStateFlow()

    init {
        // Al abrir la app, reconecta sola con el último PC usado.
        val savedAddress = _lastAddress.value
        if (savedAddress.isNotBlank() && repository.connectionState.value is ConnectionState.Disconnected) {
            repository.connect(savedAddress)
        }
    }

    fun connect(address: String) {
        val trimmed = address.trim()
        if (trimmed.isEmpty()) return

        addressStore.save(trimmed)
        _lastAddress.value = trimmed
        repository.connect(trimmed)
    }

    /** Reconecta ya con la última dirección (p. ej. justo después de conceder el permiso de red). */
    fun reconnectNow() {
        val savedAddress = _lastAddress.value
        if (savedAddress.isNotBlank()) repository.connect(savedAddress)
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
}
