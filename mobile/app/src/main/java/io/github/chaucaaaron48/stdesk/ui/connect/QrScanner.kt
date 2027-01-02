package io.github.chaucaaaron48.stdesk.ui.connect

import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.remember
import androidx.compose.runtime.rememberUpdatedState
import androidx.compose.ui.platform.LocalContext
import com.google.mlkit.vision.barcode.common.Barcode
import com.google.mlkit.vision.codescanner.GmsBarcodeScannerOptions
import com.google.mlkit.vision.codescanner.GmsBarcodeScanning

/**
 * Devuelve una función que abre el escáner de QR de Google (Google Code Scanner).
 *
 * La pantalla de la cámara la pone Google Play Services, no la app: por eso la app no necesita
 * permiso de cámara ni código de cámara propio. Si el usuario cancela, no pasa nada.
 *
 * @param onScanned texto del QR leído.
 * @param onError el escáner no se pudo abrir (p. ej. el móvil no tiene Google Play Services).
 */
@Composable
fun rememberQrScanner(onScanned: (String) -> Unit, onError: (String) -> Unit): () -> Unit {
    val context = LocalContext.current
    // rememberUpdatedState: el escáner responde tarde; así siempre llama a la versión más
    // reciente de las funciones, aunque la pantalla se haya redibujado mientras tanto.
    val currentOnScanned by rememberUpdatedState(onScanned)
    val currentOnError by rememberUpdatedState(onError)

    return remember(context) {
        {
            val options = GmsBarcodeScannerOptions.Builder()
                .setBarcodeFormats(Barcode.FORMAT_QR_CODE)
                .build()
            GmsBarcodeScanning.getClient(context, options)
                .startScan()
                .addOnSuccessListener { barcode -> barcode.rawValue?.let { currentOnScanned(it) } }
                .addOnFailureListener { error ->
                    currentOnError("No se pudo abrir el escáner de QR: ${error.message ?: error.javaClass.simpleName}")
                }
        }
    }
}
