package io.github.chaucaaaron48.stdesk.ui

import androidx.compose.animation.Crossfade
import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.getValue
import androidx.compose.runtime.remember
import androidx.compose.runtime.rememberCoroutineScope
import androidx.compose.runtime.rememberUpdatedState
import androidx.compose.ui.platform.LocalClipboard
import androidx.compose.ui.res.booleanResource
import androidx.hilt.lifecycle.viewmodel.compose.hiltViewModel
import androidx.lifecycle.compose.collectAsStateWithLifecycle
import io.github.chaucaaaron48.stdesk.data.connection.ConnectionState
import io.github.chaucaaaron48.stdesk.R
import io.github.chaucaaaron48.stdesk.ui.connect.ConnectScreen
import io.github.chaucaaaron48.stdesk.ui.connect.rememberQrScanner
import io.github.chaucaaaron48.stdesk.ui.home.HomeScreen
import io.github.chaucaaaron48.stdesk.ui.permission.LocalNetworkPermissionScreen
import io.github.chaucaaaron48.stdesk.ui.permission.rememberLocalNetworkPermission
import io.github.chaucaaaron48.stdesk.ui.theme.StDeskMotion
import kotlinx.coroutines.launch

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
    val pairing by viewModel.pairing.collectAsStateWithLifecycle()

    val scanQr = rememberQrScanner(onScanned = viewModel::pair, onError = viewModel::showPairingError)
    val pasteLink = rememberPasteLink(onPasted = viewModel::pair, onEmpty = viewModel::showPairingError)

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
                isPaired = pairing.isPaired,
                isPairing = pairing.isPairing,
                initialAddress = lastAddress,
                error = pairing.error ?: (uiState.connection as? ConnectionState.Disconnected)?.error,
                onScanQr = scanQr,
                // Solo en la versión debug (ver res/values/bools.xml): para el emulador, sin cámara.
                onPasteLink = if (booleanResource(R.bool.show_paste_link)) pasteLink else null,
                onConnect = viewModel::connect,
            )
        }
    }
}

/**
 * Devuelve una función que lee el enlace del portapapeles y se lo pasa a [onPasted]. Sirve para
 * emparejar el emulador: se copia el enlace de la consola del PC y se pega aquí.
 */
@Composable
private fun rememberPasteLink(onPasted: (String) -> Unit, onEmpty: (String) -> Unit): () -> Unit {
    val clipboard = LocalClipboard.current
    val scope = rememberCoroutineScope()
    val currentOnPasted by rememberUpdatedState(onPasted)
    val currentOnEmpty by rememberUpdatedState(onEmpty)

    return remember(clipboard, scope) {
        {
            scope.launch {
                val clip = clipboard.getClipEntry()?.clipData
                val text = clip?.takeIf { it.itemCount > 0 }?.getItemAt(0)?.text?.toString()
                if (text.isNullOrBlank()) {
                    currentOnEmpty("El portapapeles está vacío. Copia el enlace stdesk:// de la consola del PC.")
                } else {
                    currentOnPasted(text)
                }
            }
        }
    }
}

/** Pantallas de la app. */
private enum class Screen { Permission, Connect, Home }
