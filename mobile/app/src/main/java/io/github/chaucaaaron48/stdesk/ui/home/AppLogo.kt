package io.github.chaucaaaron48.stdesk.ui.home

import android.graphics.Bitmap
import androidx.compose.foundation.Image
import androidx.compose.foundation.background
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.shape.CircleShape
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.remember
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clip
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.graphics.asImageBitmap
import androidx.compose.ui.graphics.ColorFilter
import androidx.compose.ui.graphics.ImageBitmap
import androidx.compose.ui.layout.ContentScale
import androidx.compose.ui.text.font.FontWeight
import io.github.chaucaaaron48.stdesk.ui.common.rememberArtwork
import io.github.chaucaaaron48.stdesk.ui.theme.StDeskColors
import io.github.chaucaaaron48.stdesk.ui.theme.StDeskType

/**
 * Icono de la aplicación instalada en Windows, sin disco detrás: si el icono trae su propio
 * fondo (como Spotify o las apps de la Microsoft Store), ese fondo se recorta en círculo; si
 * es un logo suelto (el escudo de Brave, el de Discord), se dibuja tal cual sobre lo que
 * haya debajo. Un logo oscuro y sin color (negro o gris, como el de Cursor) se pinta de
 * blanco para que se vea sobre el fondo oscuro de la app.
 *
 * Sin icono, un círculo blanco muestra la inicial, para que cualquier reproductor (VLC,
 * Chrome...) tenga algo reconocible.
 */
@Composable
fun AppLogo(appKey: String, modifier: Modifier = Modifier, appIconId: String? = null) {
    val logo = rememberArtwork(appIconId)
    Box(
        contentAlignment = Alignment.Center,
        modifier = modifier
            .clip(CircleShape)
            .then(if (logo == null) Modifier.background(Color.White) else Modifier),
    ) {
        if (logo != null) {
            // Se quita el margen transparente de cada icono para que todos se vean del mismo tamaño.
            val icon = remember(logo) {
                val trimmed = trimTransparent(logo.bitmap)
                LogoImage(trimmed.asImageBitmap(), hasOwnBackground(trimmed), isDarkMonochrome(trimmed))
            }
            Image(
                bitmap = icon.image,
                contentDescription = displayName(appKey),
                contentScale = if (icon.filled) ContentScale.Crop else ContentScale.Fit,
                colorFilter = if (icon.darkMonochrome && !icon.filled) ColorFilter.tint(Color.White) else null,
                modifier = if (icon.filled) Modifier.fillMaxSize() else Modifier.fillMaxSize(ICON_FRACTION),
            )
        } else {
            Text(
                text = appKey.take(1).uppercase(),
                style = StDeskType.DetailTitle.copy(fontWeight = FontWeight.Bold, color = Color.Black),
            )
        }
    }
}

/** Icono ya preparado: la imagen recortada y cómo dibujarla. */
private class LogoImage(val image: ImageBitmap, val filled: Boolean, val darkMonochrome: Boolean)

/**
 * Parte del recuadro que ocupa un logo sin fondo propio. Es menos que el círculo entero de
 * los que sí lo tienen porque un logo suelto, a tamaño completo, parecería más grande.
 */
private const val ICON_FRACTION = 0.85f

/** Por debajo de esta luminosidad media (0-1) un logo cuenta como oscuro. */
private const val DARK_LUMINANCE = 0.3f

/** Por debajo de esta saturación media (0-1) un logo cuenta como gris (sin color). */
private const val GRAY_SATURATION = 0.2f

/**
 * true si los píxeles visibles de [icon] son, de media, oscuros y sin color (un logo negro
 * o gris), que se perdería sobre el fondo oscuro de la app.
 */
internal fun isDarkMonochrome(icon: Bitmap): Boolean {
    val pixels = IntArray(icon.width * icon.height)
    icon.getPixels(pixels, 0, icon.width, 0, 0, icon.width, icon.height)
    var luminance = 0f
    var saturation = 0f
    var count = 0
    for (pixel in pixels) {
        if (pixel ushr 24 < VISIBLE_ALPHA) continue
        val r = (pixel shr 16 and 0xFF) / 255f
        val g = (pixel shr 8 and 0xFF) / 255f
        val b = (pixel and 0xFF) / 255f
        val max = maxOf(r, g, b)
        val min = minOf(r, g, b)
        luminance += 0.2126f * r + 0.7152f * g + 0.0722f * b
        saturation += if (max == 0f) 0f else (max - min) / max
        count++
    }
    if (count == 0) return false
    return luminance / count < DARK_LUMINANCE && saturation / count < GRAY_SATURATION
}

/** Por debajo de esta opacidad (0-255) un píxel cuenta como margen transparente. */
private const val VISIBLE_ALPHA = 24

/**
 * Recorta los bordes transparentes de [source], dejando solo la zona con píxeles visibles.
 * Si la imagen no tiene margen o es toda transparente, la devuelve tal cual.
 */
internal fun trimTransparent(source: Bitmap): Bitmap {
    val width = source.width
    val height = source.height
    val pixels = IntArray(width * height)
    source.getPixels(pixels, 0, width, 0, 0, width, height)

    var left = width
    var top = height
    var right = -1
    var bottom = -1
    for (y in 0 until height) {
        val row = y * width
        for (x in 0 until width) {
            if (pixels[row + x] ushr 24 >= VISIBLE_ALPHA) {
                if (x < left) left = x
                if (x > right) right = x
                if (y < top) top = y
                if (y > bottom) bottom = y
            }
        }
    }

    if (right < 0) return source
    val trimmedWidth = right - left + 1
    val trimmedHeight = bottom - top + 1
    if (trimmedWidth == width && trimmedHeight == height) return source
    return Bitmap.createBitmap(source, left, top, trimmedWidth, trimmedHeight)
}

/** Desde esta opacidad (0-255) un píxel cuenta como fondo sólido. */
private const val SOLID_ALPHA = 200

/** Distancia desde cada esquina, en fracción del lado, de los puntos que se comprueban. */
private const val CORNER_INSET = 0.1f

/**
 * true si [icon] tiene un fondo propio que lo llena (un cuadrado, aunque tenga las esquinas
 * redondeadas): los cuatro puntos cercanos a sus esquinas son opacos. Un logo sobre fondo
 * transparente, como el escudo de Brave, deja al menos uno transparente.
 */
internal fun hasOwnBackground(icon: Bitmap): Boolean {
    val maxX = icon.width - 1
    val maxY = icon.height - 1
    val nearX = (maxX * CORNER_INSET).toInt()
    val farX = maxX - nearX
    val nearY = (maxY * CORNER_INSET).toInt()
    val farY = maxY - nearY
    return listOf(nearX to nearY, farX to nearY, nearX to farY, farX to farY)
        .all { (x, y) -> icon.getPixel(x, y) ushr 24 >= SOLID_ALPHA }
}

/** Nombre para mostrar de una app: "spotify" → "Spotify". */
fun displayName(appKey: String): String = appKey.replaceFirstChar { it.uppercase() }

/**
 * Tinte de la tarjeta de cada app, con los colores del diseño. Las apps sin color
 * propio usan el morado.
 */
fun cardTintFor(appKey: String): Color = when (appKey) {
    "spotify" -> StDeskColors.CardGreen
    "brave" -> StDeskColors.CardOrange
    "discord" -> StDeskColors.CardBlurple
    else -> StDeskColors.CardPurple
}
