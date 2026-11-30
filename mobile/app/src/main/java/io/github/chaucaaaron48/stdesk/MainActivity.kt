package io.github.chaucaaaron48.stdesk

import android.os.Bundle
import androidx.activity.ComponentActivity
import androidx.activity.compose.setContent
import androidx.activity.enableEdgeToEdge
import dagger.hilt.android.AndroidEntryPoint
import io.github.chaucaaaron48.stdesk.ui.StDeskApp
import io.github.chaucaaaron48.stdesk.ui.theme.STDeskTheme

/**
 * Única Activity de la app: solo aloja la interfaz de Compose. Toda la lógica
 * está en el ViewModel y en la capa de datos.
 *
 * @AndroidEntryPoint: permite que Hilt entregue ViewModels a esta pantalla.
 */
@AndroidEntryPoint
class MainActivity : ComponentActivity() {
    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        enableEdgeToEdge() // dibuja también detrás de la barra de estado
        setContent {
            STDeskTheme {
                StDeskApp()
            }
        }
    }
}
