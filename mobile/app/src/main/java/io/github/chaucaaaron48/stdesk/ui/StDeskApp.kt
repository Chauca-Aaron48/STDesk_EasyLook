package io.github.chaucaaaron48.stdesk.ui

import androidx.compose.animation.Crossfade
import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.getValue
import androidx.hilt.lifecycle.viewmodel.compose.hiltViewModel
import androidx.lifecycle.compose.collectAsStateWithLifecycle
import io.github.chaucaaaron48.stdesk.data.connection.ConnectionState
import io.github.chaucaaaron48.stdesk.ui.connect.ConnectScreen
import io.github.chaucaaaron48.stdesk.ui.home.HomeScreen
import io.github.chaucaaaron48.stdesk.ui.permission.LocalNetworkPermissionScreen
import io.github.chaucaaaron48.stdesk.ui.permission.rememberLocalNetworkPermission
import io.github.chaucaaaron48.stdesk.ui.theme.StDeskMotion

/**
 * Raíz de la interfaz: decide qué pantalla mostrar según el estado.
 *
 * Así funciona Compose: la UI es una función del estado. No se "cambia de
 * pantalla" a mano; cuando el estado cambia, Compose vuelve a llamar a esta
 * función (recomposición) y dibuja lo que corresponda.
 */
@Composable
fun StDeskApp(viewModel: DeckViewModel = hiltViewModel()) {
    // `by` + collectAsStateWithLifecycle: lee el StateFlow como una variable normal
    // y redibuja cuando cambia. Deja de escuchar si la app pasa a segundo plano.
    val uiState by viewModel.uiState.collectAsStateWithLifecycle()
    val lastAddress by viewModel.lastAddress.collectAsStateWithLifecycle()
    val appOrder by viewModel.appOrder.collectAsStateWithLifecycle()

    // Sin el permiso de red local (Android 17+) no se puede llegar al PC.
    val localNetwork = rememberLocalNetworkPermission(onGranted = viewModel::reconnectNow)

    // Al abrir la app, si falta el permiso, se pide directamente.
    LaunchedEffect(Unit) {
        if (!localNetwork.isGranted) localNetwork.request()
    }

    val screen = when {
        !localNetwork.isGranted -> Screen.Permission
        uiState.isDeckVisible -> Screen.Home
        else -> Screen.Connect
    }

    // Fundido al pasar de una pantalla a otra. La clave es solo la pantalla: los cambios
    // de estado dentro de una misma pantalla no provocan el fundido.
    Crossfade(targetState = screen, animationSpec = StDeskMotion.slowEffects(), label = "pantalla") { current ->
        when (current) {
            Screen.Permission -> LocalNetworkPermissionScreen(onRequest = localNetwork.request)

            Screen.Home -> HomeScreen(
                state = uiState,
                appOrder = appOrder,
                artworkLoader = viewModel.artworkLoader,
                videoStreamClient = viewModel.videoStreamClient,
                onInvoke = viewModel::invoke, // `::` = referencia a función (como &Clase::metodo en C++)
                onReorder = viewModel::reorderApps,
                onDisconnect = viewModel::disconnect,
                onErrorShown = viewModel::clearError,
            )

            Screen.Connect -> ConnectScreen(
                initialAddress = lastAddress,
                error = (uiState.connection as? ConnectionState.Disconnected)?.error,
                onConnect = viewModel::connect,
            )
        }
    }
}

/** Pantallas de la app. */
private enum class Screen { Permission, Connect, Home }
