package io.github.chaucaaaron48.stdesk.ui.connect

import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.text.KeyboardActions
import androidx.compose.foundation.text.KeyboardOptions
import androidx.compose.material3.Button
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.OutlinedTextField
import androidx.compose.material3.Text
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
import io.github.chaucaaaron48.stdesk.R
import io.github.chaucaaaron48.stdesk.ui.common.BrandedLayout
import io.github.chaucaaaron48.stdesk.ui.theme.STDeskTheme
import io.github.chaucaaaron48.stdesk.ui.theme.StDeskColors

/**
 * Pantalla para escribir la IP del PC.
 *
 * No recibe el ViewModel, solo datos y funciones ("state hoisting"): así se puede
 * previsualizar en Android Studio y probar sin Hilt ni red.
 */
@Composable
fun ConnectScreen(
    initialAddress: String,
    error: String?,
    onConnect: (String) -> Unit,
    modifier: Modifier = Modifier,
) {
    // Texto del campo. rememberSaveable lo conserva aunque Android recree la pantalla.
    var address by rememberSaveable(initialAddress) { mutableStateOf(initialAddress) }
    val canConnect = address.isNotBlank()

    BrandedLayout(modifier) {
        Text(text = stringResource(R.string.connect_title), style = MaterialTheme.typography.headlineMedium)
        Text(
            text = stringResource(R.string.connect_subtitle),
            style = MaterialTheme.typography.bodyMedium,
            color = StDeskColors.TextSecondary,
            textAlign = TextAlign.Center,
        )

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

        Button(
            onClick = { onConnect(address) },
            enabled = canConnect,
            modifier = Modifier.fillMaxWidth(),
        ) {
            Text(stringResource(R.string.connect_button))
        }
    }
}

/** Vista previa en el editor de Android Studio (pestaña "Split" o "Design"). */
@Preview(widthDp = 916, heightDp = 412)
@Composable
private fun ConnectScreenPreview() {
    STDeskTheme {
        ConnectScreen(initialAddress = "10.0.2.2", error = null, onConnect = {})
    }
}
