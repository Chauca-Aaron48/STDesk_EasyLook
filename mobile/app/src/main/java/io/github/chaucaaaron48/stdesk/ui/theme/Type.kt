package io.github.chaucaaaron48.stdesk.ui.theme

import androidx.compose.material3.Typography
import androidx.compose.ui.text.ExperimentalTextApi
import androidx.compose.ui.text.TextStyle
import androidx.compose.ui.text.font.Font
import androidx.compose.ui.text.font.FontFamily
import androidx.compose.ui.text.font.FontVariation
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.unit.sp
import io.github.chaucaaaron48.stdesk.R

/**
 * Fuentes del diseño (Google Fonts, licencia OFL; ver mobile/licenses):
 * - Figtree: la letra de toda la interfaz. Es una fuente variable (un solo archivo con
 *   todos los grosores); cada Font de abajo elige un grosor con FontVariation.
 * - Abril Fatface: serif gruesa, solo para la marca y el reloj (la identidad de la app).
 */
val Figtree = FontFamily(
    figtree(FontWeight.Normal),
    figtree(FontWeight.Medium),
    figtree(FontWeight.SemiBold),
    figtree(FontWeight.Bold),
)
val AbrilFatface = FontFamily(Font(R.font.abril_fatface_regular))

/**
 * Un grosor de Figtree. OptIn: elegir el grosor de una fuente variable sigue marcado como
 * experimental en Compose, aunque funciona desde Android 8 (el minSdk de la app).
 */
@OptIn(ExperimentalTextApi::class)
private fun figtree(weight: FontWeight) = Font(
    resId = R.font.figtree_variable,
    weight = weight,
    variationSettings = FontVariation.Settings(FontVariation.weight(weight.weight)),
)

/**
 * Cifras de ancho fijo ("tabular numbers"): todos los números ocupan lo mismo, así un
 * porcentaje que cambia (de 99 % a 100 %) no hace saltar el texto de alrededor.
 */
private const val TABULAR_NUMBERS = "tnum"

/**
 * Estilos de la información de reproducción.
 *
 * Los tamaños son mayores que los de Material porque el móvil se mira apoyado en la
 * mesa, a 50-70 cm, como un panel. Mínimo 14 sp en cualquier texto. Referencia: POCO F5
 * Pro en horizontal (~870 × 393 dp); en la tarjeta quedan ~165 dp de ancho para el texto
 * (~117 dp con el botón de imagen en imagen): con 20 sp caben unas 10-12 letras por línea.
 */
object StDeskType {
    /** Título en la tarjeta del carrusel. */
    val CardTitle = TextStyle(
        fontFamily = Figtree,
        fontWeight = FontWeight.SemiBold,
        fontSize = 20.sp,
        lineHeight = 25.sp,
        color = StDeskColors.Text,
    )
    val CardArtist = TextStyle(
        fontFamily = Figtree,
        fontWeight = FontWeight.Medium,
        fontSize = 16.sp,
        lineHeight = 20.sp,
        color = StDeskColors.Text.copy(alpha = 0.85f),
    )

    /** Título en la tarjeta ampliada. */
    val DetailTitle = CardTitle.copy(fontSize = 30.sp, lineHeight = 36.sp)
    val DetailArtist = CardArtist.copy(fontSize = 22.sp, lineHeight = 28.sp)
}

/**
 * Tipografía de Material, toda en Figtree y más grande que la de serie (ver StDeskType),
 * para que los componentes estándar (botones, campos de texto, avisos) sigan el mismo
 * estilo. Cada texto de la app debería salir de aquí o de StDeskType, no de tamaños sueltos.
 */
val Typography = Typography().let { base ->
    fun TextStyle.figtree(size: Int, line: Int, weight: FontWeight) = copy(
        fontFamily = Figtree,
        fontWeight = weight,
        fontSize = size.sp,
        lineHeight = line.sp,
    )
    base.copy(
        displayLarge = base.displayLarge.figtree(57, 64, FontWeight.Normal),
        displayMedium = base.displayMedium.figtree(45, 52, FontWeight.Normal),
        displaySmall = base.displaySmall.figtree(36, 44, FontWeight.Medium),
        headlineLarge = base.headlineLarge.figtree(34, 42, FontWeight.SemiBold),
        headlineMedium = base.headlineMedium.figtree(30, 38, FontWeight.SemiBold),
        headlineSmall = base.headlineSmall.figtree(26, 34, FontWeight.SemiBold),
        titleLarge = base.titleLarge.figtree(24, 30, FontWeight.SemiBold),
        titleMedium = base.titleMedium.figtree(18, 24, FontWeight.SemiBold),
        titleSmall = base.titleSmall.figtree(16, 22, FontWeight.SemiBold),
        bodyLarge = base.bodyLarge.figtree(18, 26, FontWeight.Normal),
        bodyMedium = base.bodyMedium.figtree(16, 22, FontWeight.Normal),
        bodySmall = base.bodySmall.figtree(14, 20, FontWeight.Normal),
        labelLarge = base.labelLarge.figtree(16, 22, FontWeight.SemiBold),
        labelMedium = base.labelMedium.figtree(14, 18, FontWeight.SemiBold)
            .copy(fontFeatureSettings = TABULAR_NUMBERS),
        labelSmall = base.labelSmall.figtree(14, 18, FontWeight.Medium),
    )
}
