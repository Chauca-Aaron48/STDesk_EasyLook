package io.github.chaucaaaron48.stdesk.ui.common

import androidx.activity.compose.LocalActivity
import androidx.compose.runtime.Composable
import androidx.compose.runtime.DisposableEffect
import androidx.compose.ui.platform.LocalView
import androidx.core.view.WindowCompat
import androidx.core.view.WindowInsetsCompat
import androidx.core.view.WindowInsetsControllerCompat

/**
 * Mantiene la pantalla encendida mientras se ve el deck (como un Stream Deck, que
 * nunca se apaga). DisposableEffect: lo activa al aparecer y lo desactiva al salir,
 * como un constructor/destructor (RAII en C++).
 */
@Composable
fun KeepScreenOn() {
    val view = LocalView.current
    DisposableEffect(view) {
        view.keepScreenOn = true
        onDispose { view.keepScreenOn = false }
    }
}

/**
 * Oculta las barras del sistema (estado y navegación) para usar toda la pantalla,
 * como en el diseño. Deslizando desde un borde vuelven a aparecer un momento.
 */
@Composable
fun ImmersiveMode() {
    val window = LocalActivity.current?.window ?: return
    val view = LocalView.current
    DisposableEffect(window, view) {
        val controller = WindowCompat.getInsetsController(window, view)
        controller.systemBarsBehavior = WindowInsetsControllerCompat.BEHAVIOR_SHOW_TRANSIENT_BARS_BY_SWIPE
        controller.hide(WindowInsetsCompat.Type.systemBars())
        onDispose { controller.show(WindowInsetsCompat.Type.systemBars()) }
    }
}
