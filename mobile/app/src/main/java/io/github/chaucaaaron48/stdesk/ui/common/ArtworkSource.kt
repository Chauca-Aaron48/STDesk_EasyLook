package io.github.chaucaaaron48.stdesk.ui.common

import androidx.compose.runtime.Composable
import androidx.compose.runtime.compositionLocalOf
import androidx.compose.runtime.getValue
import androidx.compose.runtime.produceState
import io.github.chaucaaaron48.stdesk.data.artwork.ArtworkLoader
import io.github.chaucaaaron48.stdesk.data.artwork.LoadedArtwork

/** De dónde descargar las carátulas: el descargador y la dirección HTTP del PC. */
class ArtworkSource(val loader: ArtworkLoader, val httpBaseUrl: String)

/**
 * Fuente de carátulas para las tarjetas. La pone HomeScreen; en las previews no existe y
 * las tarjetas muestran el hueco vacío.
 */
val LocalArtworkSource = compositionLocalOf<ArtworkSource?> { null }

/**
 * Carátula [artworkId], descargándola si hace falta. null mientras se descarga, si no
 * hay carátula o si falló. Si ya estaba descargada, se devuelve al instante.
 */
@Composable
fun rememberArtwork(artworkId: String?): LoadedArtwork? {
    val source = LocalArtworkSource.current
    if (source == null || artworkId == null) return null

    // produceState: estado que se rellena desde una corrutina. Empieza con lo que haya en
    // la caché y se vuelve a lanzar si cambia la carátula o el PC.
    val artwork by produceState(source.loader.cached(artworkId), artworkId, source) {
        value = source.loader.load(source.httpBaseUrl, artworkId)
    }
    return artwork
}
