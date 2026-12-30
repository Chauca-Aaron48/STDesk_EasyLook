package io.github.chaucaaaron48.stdesk.ui.theme

import androidx.compose.ui.graphics.Color

/**
 * Colores del diseño de Figma ("STDesk"), en un solo sitio.
 *
 * Color(0xAARRGGBB): los dos primeros dígitos hexadecimales son la opacidad
 * (alfa). Por ejemplo, 0x9B = 155/255 ≈ 61 %.
 */
object StDeskColors {
    /** Fondo base del tema. */
    val Background = Color(0xFF132C5B)

    val PanelBackground = Color(0xFF101827)
    val DockSurface = Color(0xFF202C40)
    val DockBorder = Color(0xFF34435C)
    val DockIcon = Color(0xFFD6DFED)
    val DisconnectIcon = Color(0xFFF2A7AD)
    val CardBorder = Color(0x45FFFFFF)

    /** Texto principal. */
    val Text = Color.White

    /** Texto secundario (artista): blanco al 61 %. */
    val TextSecondary = Color(0x9BFFFFFF)

    /** Hueco de la carátula mientras no hay imagen (blanco al 8 %). */
    val ArtworkPlaceholder = Color(0x14FFFFFF)

    /** Botones de reproducción y pista de las barras. */
    val Control = Color(0xFFD9D9D9)

    /**
     * Cápsula de cristal detrás de anterior, reproducir y siguiente (ver MediaControls).
     * Relleno: blanco al 16 % arriba y al 5 % abajo, como un cristal que recibe luz desde
     * arriba. Borde: un brillo fuerte arriba a la izquierda (55 %), casi nada en el centro
     * (5 %) y un reflejo suave abajo a la derecha (22 %).
     */
    val GlassFillTop = Color(0x29FFFFFF)
    val GlassFillBottom = Color(0x0DFFFFFF)
    val GlassRimLight = Color(0x8CFFFFFF)
    val GlassRimFaint = Color(0x0DFFFFFF)
    val GlassRimReflection = Color(0x38FFFFFF)

    /** Parte rellena de la barra de volumen de cristal (blanco al 35 %). */
    val GlassVolumeFill = Color(0x59FFFFFF)

    /** Fondo de los botones redondos de las esquinas (cerrar, imagen en imagen): negro al 20 %. */
    val RoundButton = Color(0x33000000)

    /** Fondo del botón de cerrar mientras se presiona. */
    val CloseButtonPressed = Color(0xFFE5484D)


    /** Superficie elevada del tema Material. */
    val Dock = Color(0x701C30B2)

    /** Pantalla del reloj: fondo casi negro y número muy tenue (12 %), para no quemar el OLED. */
    val ClockBackground = Color(0xFF091120)
    val ClockText = Color(0x1FEFF0F7)

    /**
     * Tintes de las tarjetas: verde, naranja y morado translúcidos, que se mezclan con
     * el fondo. Más adelante se sacarán de los colores de la carátula.
     */
    val CardGreen = Color(0x476EFF5B)
    val CardOrange = Color(0x78D27812)
    val CardPurple = Color(0x38A32CDB)

    /** Tinte de la tarjeta de Discord: su azul violáceo ("blurple"), translúcido. */
    val CardBlurple = Color(0x5C5865F2)

    /** Aro alrededor de quien habla en Discord (el verde que usa Discord). */
    val Speaking = Color(0xFF23A55A)

    /** Fondo del micrófono o los auriculares cuando están silenciados. */
    val MutedButton = Color(0xFFE5484D)

    /** Calidad de la conexión de voz de Discord (colores claros, para leerse sobre la tarjeta). */
    val ConnectionGood = Color(0xFF57F287)
    val ConnectionMedium = Color(0xFFFEE75C)
    val ConnectionBad = Color(0xFFFF7A7D)
}
