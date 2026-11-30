package io.github.chaucaaaron48.stdesk.ui.permission

import android.Manifest
import android.content.Context
import android.content.Intent
import android.content.pm.PackageManager
import android.net.Uri
import android.os.Build
import android.provider.Settings
import androidx.activity.compose.rememberLauncherForActivityResult
import androidx.activity.result.contract.ActivityResultContracts
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.filled.Wifi
import androidx.compose.material3.Button
import androidx.compose.material3.Icon
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.OutlinedButton
import androidx.compose.material3.Scaffold
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.platform.LocalContext
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.text.style.TextAlign
import androidx.compose.ui.unit.dp
import androidx.core.content.ContextCompat
import androidx.lifecycle.compose.LifecycleResumeEffect
import io.github.chaucaaaron48.stdesk.R

/** Versión de Android (17) desde la que hace falta el permiso de red local. */
private const val LOCAL_NETWORK_PERMISSION_SDK = 37

/** Estado del permiso de red local y forma de pedirlo. */
class LocalNetworkPermissionState(
    val isGranted: Boolean,
    val request: () -> Unit,
)

/**
 * Comprueba y pide el permiso de red local (ACCESS_LOCAL_NETWORK).
 *
 * Sin él, Android 17+ descarta en silencio cualquier conexión a una IP local, y
 * la app no podría llegar al PC. En versiones anteriores se considera concedido.
 *
 * @param onGranted se llama cuando el usuario acaba de concederlo (para reconectar
 * sin esperar al siguiente reintento).
 */
@Composable
fun rememberLocalNetworkPermission(onGranted: () -> Unit): LocalNetworkPermissionState {
    val context = LocalContext.current
    var isGranted by remember { mutableStateOf(isLocalNetworkGranted(context)) }

    // Lanzador del diálogo del sistema "¿Permitir que STDesk acceda a la red local?".
    val launcher = rememberLauncherForActivityResult(ActivityResultContracts.RequestPermission()) { granted ->
        isGranted = granted
        if (granted) onGranted()
    }

    // Se vuelve a comprobar cada vez que la app vuelve al primer plano: el usuario
    // puede haberlo concedido desde los Ajustes del teléfono.
    LifecycleResumeEffect(Unit) {
        val grantedNow = isLocalNetworkGranted(context)
        if (grantedNow && !isGranted) onGranted()
        isGranted = grantedNow
        onPauseOrDispose { }
    }

    return LocalNetworkPermissionState(
        isGranted = isGranted,
        request = {
            if (Build.VERSION.SDK_INT >= LOCAL_NETWORK_PERMISSION_SDK) {
                launcher.launch(Manifest.permission.ACCESS_LOCAL_NETWORK)
            }
        },
    )
}

private fun isLocalNetworkGranted(context: Context): Boolean =
    Build.VERSION.SDK_INT < LOCAL_NETWORK_PERMISSION_SDK ||
        ContextCompat.checkSelfPermission(context, Manifest.permission.ACCESS_LOCAL_NETWORK) ==
        PackageManager.PERMISSION_GRANTED

/**
 * Pantalla que explica por qué se necesita el permiso.
 *
 * Tiene dos botones porque, si el usuario lo deniega dos veces, Android deja de
 * mostrar el diálogo y la única forma de concederlo es desde los Ajustes.
 */
@Composable
fun LocalNetworkPermissionScreen(onRequest: () -> Unit, modifier: Modifier = Modifier) {
    val context = LocalContext.current

    Scaffold(modifier = modifier) { innerPadding ->
        Column(
            modifier = Modifier
                .padding(innerPadding)
                .fillMaxSize()
                .padding(24.dp),
            verticalArrangement = Arrangement.spacedBy(16.dp, Alignment.CenterVertically),
            horizontalAlignment = Alignment.CenterHorizontally,
        ) {
            Icon(
                imageVector = Icons.Filled.Wifi,
                contentDescription = null,
                tint = MaterialTheme.colorScheme.primary,
                modifier = Modifier.size(48.dp),
            )
            Text(
                text = stringResource(R.string.permission_title),
                style = MaterialTheme.typography.titleLarge,
                textAlign = TextAlign.Center,
            )
            Text(
                text = stringResource(R.string.permission_explanation),
                style = MaterialTheme.typography.bodyMedium,
                color = MaterialTheme.colorScheme.onSurfaceVariant,
                textAlign = TextAlign.Center,
            )
            Button(onClick = onRequest, modifier = Modifier.fillMaxWidth()) {
                Text(stringResource(R.string.permission_grant))
            }
            OutlinedButton(onClick = { openAppSettings(context) }, modifier = Modifier.fillMaxWidth()) {
                Text(stringResource(R.string.permission_open_settings))
            }
        }
    }
}

/** Abre la página de Ajustes de esta app, donde se gestionan sus permisos. */
private fun openAppSettings(context: Context) {
    val intent = Intent(
        Settings.ACTION_APPLICATION_DETAILS_SETTINGS,
        Uri.fromParts("package", context.packageName, null),
    )
    context.startActivity(intent)
}
