package io.github.chaucaaaron48.stdesk.ui.theme

import androidx.compose.material3.Typography
import androidx.compose.ui.text.TextStyle
import androidx.compose.ui.text.font.Font
import androidx.compose.ui.text.font.FontFamily
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.unit.sp
import io.github.chaucaaaron48.stdesk.R

/**
 * Fuentes del diseño (Google Fonts, licencia OFL; ver mobile/licenses):
 * - Anton: condensada, para títulos y textos.
 * - Abril Fatface: serif gruesa, para el reloj y los tiempos.
 */
val Anton = FontFamily(Font(R.font.anton_regular))
val AbrilFatface = FontFamily(Font(R.font.abril_fatface_regular))

/** Estilos de la información de reproducción. */
object StDeskType {
    /** Título en la tarjeta del carrusel. */
    val CardTitle = TextStyle(
        fontFamily = FontFamily.SansSerif,
        fontWeight = FontWeight.SemiBold,
        fontSize = 15.sp,
        lineHeight = 19.sp,
        color = StDeskColors.Text,
    )
    val CardArtist = TextStyle(
        fontFamily = FontFamily.SansSerif,
        fontSize = 12.sp,
        color = StDeskColors.Text.copy(alpha = 0.85f),
    )

    /** Título en la tarjeta ampliada. */
    val DetailTitle = CardTitle.copy(fontSize = 20.sp, lineHeight = 25.sp)
    val DetailArtist = CardArtist.copy(fontSize = 17.sp)
}

/**
 * Tipografía de Material con Anton, para que los componentes estándar (botones,
 * campos de texto) sigan el mismo estilo.
 */
val Typography = Typography().let { base ->
    base.copy(
        displaySmall = base.displaySmall.copy(fontFamily = Anton),
        headlineMedium = base.headlineMedium.copy(fontFamily = Anton),
        titleLarge = base.titleLarge.copy(fontFamily = Anton),
        titleMedium = base.titleMedium.copy(fontFamily = Anton),
        labelLarge = base.labelLarge.copy(fontFamily = Anton, fontSize = 16.sp),
    )
}
