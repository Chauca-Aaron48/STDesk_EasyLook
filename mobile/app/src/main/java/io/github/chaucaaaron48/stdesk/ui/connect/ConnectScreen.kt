package io.github.chaucaaaron48.stdesk.ui.connect

import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.text.KeyboardActions
import androidx.compose.foundation.text.KeyboardOptions
import androidx.compose.material3.Button
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.OutlinedTextField
import androidx.compose.material3.Scaffold
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.text.input.ImeAction
import androidx.compose.ui.text.input.KeyboardType
import androidx.compose.ui.tooling.preview.Preview
import androidx.compose.ui.unit.dp
import io.github.chaucaaaron48.stdesk.R
import io.github.chaucaaaron48.stdesk.ui.theme.STDeskTheme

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
    // Texto del campo. rememberSaveable lo conserva aunque se gire la pantalla.
    var address by rememberSaveable(initialAddress) { mutableStateOf(initialAddress) }
    val canConnect = address.isNotBlank()

    Scaffold(modifier = modifier) { innerPadding ->
        Column(
            modifier = Modifier
                .padding(innerPadding)
                .fillMaxSize()
                .padding(24.dp),
            verticalArrangement = Arrangement.spacedBy(16.dp, Alignment.CenterVertically),
            horizontalAlignment = Alignment.CenterHorizontally,
        ) {
            Text(
                text = stringResource(R.string.app_name),
                style = MaterialTheme.typography.displaySmall,
                color = MaterialTheme.colorScheme.primary,
            )
            Text(text = stringResource(R.string.connect_title), style = MaterialTheme.typography.titleLarge)
            Text(
                text = stringResource(R.string.connect_subtitle),
                style = MaterialTheme.typography.bodyMedium,
                color = MaterialTheme.colorScheme.onSurfaceVariant,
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
}

/** Vista previa en el editor de Android Studio (pestaña "Split" o "Design"). */
@Preview(showBackground = true)
@Composable
private fun ConnectScreenPreview() {
    STDeskTheme {
        ConnectScreen(initialAddress = "10.0.2.2", error = null, onConnect = {})
    }
}
