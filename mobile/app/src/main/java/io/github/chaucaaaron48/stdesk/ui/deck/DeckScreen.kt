package io.github.chaucaaaron48.stdesk.ui.deck

import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.padding
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.automirrored.filled.Logout
import androidx.compose.material3.CircularProgressIndicator
import androidx.compose.material3.ExperimentalMaterial3Api
import androidx.compose.material3.Icon
import androidx.compose.material3.IconButton
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Scaffold
import androidx.compose.material3.SnackbarHost
import androidx.compose.material3.SnackbarHostState
import androidx.compose.material3.Text
import androidx.compose.material3.TopAppBar
import androidx.compose.runtime.Composable
import androidx.compose.runtime.DisposableEffect
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.remember
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.platform.LocalView
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.text.style.TextAlign
import androidx.compose.ui.unit.dp
import io.github.chaucaaaron48.stdesk.R
import io.github.chaucaaaron48.stdesk.data.connection.ConnectionState
import io.github.chaucaaaron48.stdesk.ui.DeckUiState
import kotlin.math.ceil
import kotlinx.serialization.json.JsonObject

/**
 * Pantalla principal: barra con el estado de la conexión y la cuadrícula de
 * widgets que envía el PC.
 */
@OptIn(ExperimentalMaterial3Api::class) // TopAppBar aún está marcada como experimental
@Composable
fun DeckScreen(
    state: DeckUiState,
    onInvoke: (action: String, args: JsonObject?) -> Unit,
    onDisconnect: () -> Unit,
    onErrorShown: () -> Unit,
    modifier: Modifier = Modifier,
) {
    KeepScreenOn()

    // Muestra los errores del PC (p. ej. "Unknown action") como un aviso temporal.
    // LaunchedEffect se vuelve a ejecutar cada vez que cambia lastError.
    val snackbarHostState = remember { SnackbarHostState() }
    val lastError = state.deck.lastError
    LaunchedEffect(lastError) {
        if (lastError != null) {
            snackbarHostState.showSnackbar(lastError)
            onErrorShown()
        }
    }

    Scaffold(
        modifier = modifier,
        topBar = {
            TopAppBar(
                title = {
                    Column {
                        Text(state.deck.serverName ?: stringResource(R.string.app_name))
                        Text(
                            text = connectionLabel(state.connection),
                            style = MaterialTheme.typography.labelMedium,
                            color = connectionColor(state.connection),
                        )
                        // Motivo del último fallo (p. ej. "Connection refused"), para
                        // saber por qué no conecta sin tener que mirar los logs.
                        val retryReason = (state.connection as? ConnectionState.WaitingToRetry)?.reason
                        if (retryReason != null) {
                            Text(
                                text = retryReason,
                                style = MaterialTheme.typography.labelSmall,
                                color = MaterialTheme.colorScheme.onSurfaceVariant,
                                maxLines = 2,
                            )
                        }
                    }
                },
                actions = {
                    IconButton(onClick = onDisconnect) {
                        Icon(
                            imageVector = Icons.AutoMirrored.Filled.Logout,
                            contentDescription = stringResource(R.string.deck_disconnect),
                        )
                    }
                },
            )
        },
        snackbarHost = { SnackbarHost(snackbarHostState) },
    ) { innerPadding ->
        Box(
            modifier = Modifier
                .padding(innerPadding)
                .fillMaxSize()
                .padding(8.dp),
        ) {
            val layout = state.deck.layout
            when {
                !state.deck.isProtocolSupported ->
                    CenteredMessage(stringResource(R.string.deck_unsupported_protocol))

                // Aún no ha llegado el layout (primera conexión): indicador de carga.
                layout == null ->
                    CenteredMessage(stringResource(R.string.deck_waiting_layout), showProgress = true)

                else -> DeckGrid(
                    layout = layout,
                    topics = state.deck.topics,
                    // Sin conexión, los botones se ven apagados y no se pueden pulsar.
                    enabled = state.connection is ConnectionState.Connected,
                    onInvoke = onInvoke,
                )
            }
        }
    }
}

/** Texto del estado de la conexión para la barra superior. */
@Composable
private fun connectionLabel(connection: ConnectionState): String = when (connection) {
    is ConnectionState.Connected -> stringResource(R.string.status_connected)
    is ConnectionState.Connecting -> stringResource(R.string.status_connecting)
    is ConnectionState.WaitingToRetry ->
        stringResource(R.string.status_retrying, ceil(connection.delayMillis / 1_000.0).toInt())
    is ConnectionState.Disconnected -> stringResource(R.string.status_disconnected)
}

@Composable
private fun connectionColor(connection: ConnectionState): Color = when (connection) {
    is ConnectionState.Connected -> MaterialTheme.colorScheme.primary
    is ConnectionState.Connecting -> MaterialTheme.colorScheme.onSurfaceVariant
    is ConnectionState.WaitingToRetry, is ConnectionState.Disconnected -> MaterialTheme.colorScheme.error
}

@Composable
private fun CenteredMessage(text: String, showProgress: Boolean = false) {
    Column(
        modifier = Modifier.fillMaxSize(),
        verticalArrangement = Arrangement.spacedBy(16.dp, Alignment.CenterVertically),
        horizontalAlignment = Alignment.CenterHorizontally,
    ) {
        if (showProgress) CircularProgressIndicator()
        Text(text = text, textAlign = TextAlign.Center, style = MaterialTheme.typography.bodyLarge)
    }
}

/**
 * Mantiene la pantalla encendida mientras se ve el deck (como un Stream Deck, que
 * nunca se apaga). DisposableEffect: lo activa al aparecer y lo desactiva al salir,
 * como un constructor/destructor (RAII en C++).
 */
@Composable
private fun KeepScreenOn() {
    val view = LocalView.current
    DisposableEffect(view) {
        view.keepScreenOn = true
        onDispose { view.keepScreenOn = false }
    }
}
