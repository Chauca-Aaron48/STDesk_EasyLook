package io.github.chaucaaaron48.stdesk.ui.connect

import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.text.KeyboardActions
import androidx.compose.foundation.text.KeyboardOptions
import androidx.compose.material3.Button
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.OutlinedButton
import androidx.compose.material3.OutlinedTextField
import androidx.compose.material3.Text
import androidx.compose.material3.TextButton
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.runtime.setValue
import androidx.compose.ui.Modifier
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.text.input.ImeAction
import androidx.compose.ui.text.input.KeyboardType
import androidx.compose.ui.text.style.TextAlign
import androidx.compose.ui.tooling.preview.Preview
import androidx.compose.ui.unit.dp
import io.github.chaucaaaron48.stdesk.R
import io.github.chaucaaaron48.stdesk.ui.common.BrandedLayout
import io.github.chaucaaaron48.stdesk.ui.theme.STDeskTheme
import io.github.chaucaaaron48.stdesk.ui.theme.StDeskColors

/**
 * Pantalla para emparejar con el PC (escaneando su QR) o, si ya está emparejado, para
 * conectarse a otra IP del mismo PC.
 *
 * No recibe el ViewModel, solo datos y funciones ("state hoisting"): así se puede
 * previsualizar en Android Studio y probar sin Hilt ni red.
 *
 * @param onPasteLink empareja con un enlace copiado; null para no mostrar el botón (solo se
 *   muestra en la versión debug, pensado para el emulador, que no puede escanear).
 */
@Composable
fun ConnectScreen(
    isPaired: Boolean,
    isPairing: Boolean,
    initialAddress: String,
    error: String?,
    onScanQr: () -> Unit,
    onPasteLink: (() -> Unit)?,
    onConnect: (String) -> Unit,
    modifier: Modifier = Modifier,
) {
    // Texto del campo. rememberSaveable lo conserva aunque Android recree la pantalla.
    var address by rememberSaveable(initialAddress) { mutableStateOf(initialAddress) }
    val canConnect = address.isNotBlank() && !isPairing

    BrandedLayout(modifier) {
        Text(text = stringResource(R.string.connect_title), style = MaterialTheme.typography.headlineMedium)
        Text(
            text = stringResource(if (isPaired) R.string.connect_subtitle_paired else R.string.connect_subtitle),
            style = MaterialTheme.typography.bodyMedium,
            color = StDeskColors.TextSecondary,
            textAlign = TextAlign.Center,
        )

        Row(horizontalArrangement = Arrangement.spacedBy(12.dp), modifier = Modifier.fillMaxWidth()) {
            Button(onClick = onScanQr, enabled = !isPairing, modifier = Modifier.weight(1f)) {
                Text(stringResource(if (isPairing) R.string.connect_pairing else R.string.connect_scan_qr))
            }
            if (onPasteLink != null) {
                TextButton(onClick = onPasteLink, enabled = !isPairing) {
                    Text(stringResource(R.string.connect_paste_link))
                }
            }
        }

        if (isPaired) {
            OutlinedTextField(
                value = address,
                onValueChange = { address = it },
                label = { Text(stringResource(R.string.connect_address_label)) },
                placeholder = { Text("192.168.1.20") },
                supportingText = { Text(error ?: stringResource(R.string.connect_address_hint)) },
                isError = error != null,
                singleLine = true,
                // Teclado con puntos y dos puntos a mano; la tecla "Ir" conecta.
                keyboardOptions = KeyboardOptions(keyboardType = KeyboardType.Uri, imeAction = ImeAction.Go),
                keyboardActions = KeyboardActions(onGo = { if (canConnect) onConnect(address) }),
                modifier = Modifier.fillMaxWidth(),
            )

            OutlinedButton(
                onClick = { onConnect(address) },
                enabled = canConnect,
                modifier = Modifier.fillMaxWidth(),
            ) {
                Text(stringResource(R.string.connect_button))
            }
        } else if (error != null) {
            Text(
                text = error,
                style = MaterialTheme.typography.bodyMedium,
                color = MaterialTheme.colorScheme.error,
                textAlign = TextAlign.Center,
            )
        }
    }
}

/** Vista previa en el editor de Android Studio (pestaña "Split" o "Design"). */
@Preview(widthDp = 916, heightDp = 412)
@Composable
private fun ConnectScreenPreview() {
    STDeskTheme {
        ConnectScreen(
            isPaired = false,
            isPairing = false,
            initialAddress = "",
            error = null,
            onScanQr = {},
            onPasteLink = {},
            onConnect = {},
        )
    }
}

@Preview(widthDp = 916, heightDp = 412)
@Composable
private fun ConnectScreenPairedPreview() {
    STDeskTheme {
        ConnectScreen(
            isPaired = true,
            isPairing = false,
            initialAddress = "192.168.1.20:8765",
            error = "El PC ya no reconoce este móvil: puede que le hayan quitado el acceso. Vuelve a escanear el QR.",
            onScanQr = {},
            onPasteLink = null,
            onConnect = {},
        )
    }
}
