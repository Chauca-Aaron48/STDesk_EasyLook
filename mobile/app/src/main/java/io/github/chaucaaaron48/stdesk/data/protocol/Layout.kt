package io.github.chaucaaaron48.stdesk.data.protocol

import kotlinx.serialization.KSerializer
import kotlinx.serialization.SerialName
import kotlinx.serialization.Serializable
import kotlinx.serialization.SerializationException
import kotlinx.serialization.builtins.ListSerializer
import kotlinx.serialization.encoding.Decoder
import kotlinx.serialization.encoding.Encoder
import kotlinx.serialization.json.JsonDecoder
import kotlinx.serialization.json.JsonObject
import kotlinx.serialization.json.JsonPrimitive
import kotlinx.serialization.json.jsonArray

/**
 * Cuadrícula que la app debe dibujar, tal como la envía el PC en un [LayoutMessage].
 *
 * @property columns número de columnas de la cuadrícula.
 * @property rows número de filas.
 * @property widgets widgets que la app sabe dibujar. Los de tipo desconocido ya se
 * han descartado al leer el JSON (ver [LenientWidgetListSerializer]).
 */
@Serializable
data class DeckLayout(
    val version: Int = 1,
    val columns: Int,
    val rows: Int,
    @Serializable(with = LenientWidgetListSerializer::class)
    val widgets: List<Widget> = emptyList(),
)

/**
 * Elemento de la cuadrícula. Todos tienen posición y tamaño; cada tipo añade sus
 * propios campos. El campo "type" del JSON indica cuál es.
 *
 * Las posiciones empiezan en 0. [columnSpan] y [rowSpan] indican cuántas celdas
 * ocupa (por defecto 1).
 */
@Serializable
sealed interface Widget {
    val id: String
    val column: Int
    val row: Int
    val columnSpan: Int
    val rowSpan: Int
}

/** Botón que, al pulsarlo, envía un [InvokeMessage] con [action]. */
@Serializable
@SerialName("button")
data class ButtonWidget(
    override val id: String,
    override val column: Int,
    override val row: Int,
    override val columnSpan: Int = 1,
    override val rowSpan: Int = 1,
    val label: String,
    val icon: String? = null,
    val action: String,
    /** Argumentos que se envían con la acción, p. ej. `{"source": "spotify"}`. */
    val args: JsonObject? = null,
) : Widget {
    /** Filtro de app al que apunta el botón ("spotify"...), si lo tiene. */
    val source: String?
        get() = args?.stringOrNull(SOURCE_ARGUMENT)
}

/**
 * Muestra una canción.
 *
 * - Sin [source]: la del topic [state] (normalmente "media.nowPlaying", la sesión actual).
 * - Con [source]: la de esa app, tomada del topic "media.sessions".
 */
@Serializable
@SerialName("nowPlaying")
data class NowPlayingWidget(
    override val id: String,
    override val column: Int,
    override val row: Int,
    override val columnSpan: Int = 1,
    override val rowSpan: Int = 1,
    val state: String,
    val source: String? = null,
) : Widget

/**
 * Volumen de una app (su barra en el mezclador de Windows), tomado del topic
 * "audio.sessions". Deslizar envía [AudioActions.SET_VOLUME]; el altavoz, [AudioActions.TOGGLE_MUTE].
 *
 * [source] es obligatorio: un widget "volume" sin él no se entiende y se ignora.
 */
@Serializable
@SerialName("volume")
data class VolumeWidget(
    override val id: String,
    override val column: Int,
    override val row: Int,
    override val columnSpan: Int = 1,
    override val rowSpan: Int = 1,
    val source: String,
) : Widget

/** Nombre del argumento de las acciones media.* y audio.* que indica la app (ver PROTOCOL.md). */
const val SOURCE_ARGUMENT = "source"

/** Acciones de audio que la app envía por su cuenta (sin que vengan en el layout). */
object AudioActions {
    const val SET_VOLUME = "audio.setVolume"
    const val TOGGLE_MUTE = "audio.toggleMute"

    /** Argumento de [SET_VOLUME]: nivel de 0 a 100. */
    const val LEVEL_ARGUMENT = "level"
}

/** Lee un campo de texto de un objeto JSON; null si no existe o no es texto. */
private fun JsonObject.stringOrNull(key: String): String? =
    (this[key] as? JsonPrimitive)?.takeIf { it.isString }?.content

/** Reloj local del teléfono; no necesita al PC. [format] usa el patrón de java.time. */
@Serializable
@SerialName("clock")
data class ClockWidget(
    override val id: String,
    override val column: Int,
    override val row: Int,
    override val columnSpan: Int = 1,
    override val rowSpan: Int = 1,
    val format: String = "HH:mm",
) : Widget

/**
 * Lee la lista de widgets descartando los que no se entienden, en lugar de fallar.
 *
 * El protocolo exige compatibilidad hacia delante: si el PC añade un tipo de widget
 * nuevo ("todoist", por ejemplo), una versión antigua de la app debe ignorarlo y
 * dibujar el resto. Con el comportamiento por defecto, un solo widget desconocido
 * haría fallar el layout entero.
 */
internal object LenientWidgetListSerializer : KSerializer<List<Widget>> {
    private val delegate = ListSerializer(Widget.serializer())

    override val descriptor = delegate.descriptor

    override fun deserialize(decoder: Decoder): List<Widget> {
        // Solo se puede hacer con JSON: se lee el array "en crudo" y se convierte
        // elemento a elemento, cada uno en su propio try/catch.
        val jsonDecoder = decoder as? JsonDecoder ?: return delegate.deserialize(decoder)
        val elements = jsonDecoder.decodeJsonElement().jsonArray

        return elements.mapNotNull { element ->
            try {
                jsonDecoder.json.decodeFromJsonElement(Widget.serializer(), element)
            } catch (_: SerializationException) {
                null // tipo desconocido o widget incompleto: se ignora
            }
        }
    }

    override fun serialize(encoder: Encoder, value: List<Widget>) =
        delegate.serialize(encoder, value)
}
