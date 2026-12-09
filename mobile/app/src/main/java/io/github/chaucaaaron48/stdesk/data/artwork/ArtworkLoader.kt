package io.github.chaucaaaron48.stdesk.data.artwork

import android.graphics.Bitmap
import android.graphics.BitmapFactory
import androidx.palette.graphics.Palette
import java.io.IOException
import javax.inject.Inject
import javax.inject.Singleton
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.withContext
import okhttp3.OkHttpClient
import okhttp3.Request

/**
 * Carátula descargada.
 *
 * @property color color más llamativo de la imagen (ARGB), para teñir el fondo; null si
 * la imagen no tiene ninguno claro (p. ej. en blanco y negro).
 */
class LoadedArtwork(val bitmap: Bitmap, val color: Int?)

/**
 * Descarga las carátulas que publica el PC en `GET /assets/{id}` y guarda las últimas en
 * memoria. Como el id depende del contenido, una carátula ya descargada nunca cambia.
 */
@Singleton
class ArtworkLoader @Inject constructor(private val client: OkHttpClient) {

    // LinkedHashMap en orden de acceso: al llenarse, descarta la que lleva más tiempo sin
    // usarse (caché LRU). Se protege con synchronized porque se usa desde varios hilos.
    private val cache = object : LinkedHashMap<String, LoadedArtwork>(CACHE_SIZE, 0.75f, true) {
        override fun removeEldestEntry(eldest: MutableMap.MutableEntry<String, LoadedArtwork>) = size > CACHE_SIZE
    }

    /** La carátula si ya está descargada; null si no. No hace nada lento. */
    fun cached(artworkId: String): LoadedArtwork? = synchronized(cache) { cache[artworkId] }

    /** Descarga la carátula (o la devuelve de la caché). null si no se pudo. */
    suspend fun load(httpBaseUrl: String, artworkId: String): LoadedArtwork? {
        cached(artworkId)?.let { return it }

        // Dispatchers.IO: red y decodificación fuera del hilo de la interfaz.
        return withContext(Dispatchers.IO) {
            try {
                val request = Request.Builder().url("$httpBaseUrl/assets/$artworkId").build()
                client.newCall(request).execute().use { response ->
                    if (!response.isSuccessful) return@withContext null
                    val bytes = response.body.bytes()
                    val bitmap = BitmapFactory.decodeByteArray(bytes, 0, bytes.size) ?: return@withContext null
                    LoadedArtwork(bitmap, dominantColor(bitmap)).also { synchronized(cache) { cache[artworkId] = it } }
                }
            } catch (_: IOException) {
                null // el PC no responde o la conexión se cortó: se muestra el hueco vacío
            } catch (_: IllegalArgumentException) {
                null // dirección mal formada
            }
        }
    }

    private fun dominantColor(bitmap: Bitmap): Int? {
        val palette = Palette.from(bitmap).generate()
        // Se prefiere un color vivo; si no lo hay, el más abundante.
        return (palette.vibrantSwatch ?: palette.darkVibrantSwatch ?: palette.dominantSwatch)?.rgb
    }

    private companion object {
        const val CACHE_SIZE = 32
    }
}
