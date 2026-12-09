package io.github.chaucaaaron48.stdesk.ui.theme

import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.darkColorScheme
import androidx.compose.runtime.Composable
import androidx.compose.ui.graphics.Color

/**
 * Esquema de colores de Material construido con los colores del diseño.
 *
 * Es siempre oscuro y no usa los colores dinámicos del fondo de pantalla (Android 12+):
 * la app tiene una identidad visual propia.
 */
private val ColorScheme = darkColorScheme(
    primary = StDeskColors.Control,
    onPrimary = StDeskColors.Background,
    background = StDeskColors.Background,
    onBackground = StDeskColors.Text,
    surface = StDeskColors.Background,
    onSurface = StDeskColors.Text,
    onSurfaceVariant = StDeskColors.TextSecondary,
    surfaceContainerHighest = StDeskColors.Dock,
    secondaryContainer = Color(0xFF1C3A73),
    onSecondaryContainer = StDeskColors.Text,
    tertiaryContainer = Color(0xFF2A2F6B),
    primaryContainer = Color(0xFF1C3A73),
    onPrimaryContainer = StDeskColors.Text,
    outline = StDeskColors.TextSecondary,
    error = Color(0xFFFF8A80),
)

@Composable
fun STDeskTheme(content: @Composable () -> Unit) {
    MaterialTheme(
        colorScheme = ColorScheme,
        typography = Typography,
        content = content,
    )
}
