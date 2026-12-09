package io.github.chaucaaaron48.stdesk.ui.common

import androidx.compose.runtime.Composable
import androidx.compose.ui.res.stringResource
import io.github.chaucaaaron48.stdesk.R
import io.github.chaucaaaron48.stdesk.data.connection.ConnectionState
import kotlin.math.ceil

/** Texto del estado de la conexión ("Conectado", "Sin conexión · reintentando en 3 s"...). */
@Composable
fun connectionLabel(connection: ConnectionState): String = when (connection) {
    is ConnectionState.Connected -> stringResource(R.string.status_connected)
    is ConnectionState.Connecting -> stringResource(R.string.status_connecting)
    is ConnectionState.WaitingToRetry ->
        stringResource(R.string.status_retrying, ceil(connection.delayMillis / 1_000.0).toInt())
    is ConnectionState.Disconnected -> stringResource(R.string.status_disconnected)
}
