package io.github.chaucaaaron48.stdesk.ui.home

import androidx.compose.animation.core.Animatable
import androidx.compose.animation.core.AnimationVector1D
import androidx.compose.animation.core.animateFloatAsState
import androidx.compose.foundation.background
import androidx.compose.foundation.border
import androidx.compose.foundation.clickable
import androidx.compose.foundation.gestures.detectDragGesturesAfterLongPress
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxHeight
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.requiredSize
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.shape.CircleShape
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.material3.Icon
import androidx.compose.runtime.Composable
import androidx.compose.runtime.SideEffect
import androidx.compose.runtime.getValue
import androidx.compose.runtime.key
import androidx.compose.runtime.mutableFloatStateOf
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.rememberCoroutineScope
import androidx.compose.runtime.rememberUpdatedState
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clip
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.graphics.graphicsLayer
import androidx.compose.ui.graphics.vector.ImageVector
import androidx.compose.ui.hapticfeedback.HapticFeedbackType
import androidx.compose.ui.input.pointer.pointerInput
import androidx.compose.ui.platform.LocalDensity
import androidx.compose.ui.platform.LocalHapticFeedback
import androidx.compose.ui.semantics.Role
import androidx.compose.ui.unit.dp
import androidx.compose.ui.zIndex
import io.github.chaucaaaron48.stdesk.ui.common.staggeredEntrance
import io.github.chaucaaaron48.stdesk.ui.theme.StDeskColors
import io.github.chaucaaaron48.stdesk.ui.theme.StDeskMotion
import kotlinx.coroutines.CoroutineStart
import kotlinx.coroutines.launch

/** Altura del dock y de sus botones laterales (diseño: 54 dp). */
val DockHeight = 54.dp

/** Esquinas del dock (diseño: 20 dp). */
private val DockShape = RoundedCornerShape(20.dp)

/**
 * Barra inferior con el logo de cada app que suena. Tocar un logo lleva a su tarjeta
 * en el carrusel; mantenerlo pulsado y arrastrarlo cambia el orden de las apps (también
 * el de las tarjetas).
 *
 * @param appKeys apps en el mismo orden que las tarjetas del carrusel.
 * @param onReorder se llama al soltar un logo en otro sitio, con el orden nuevo.
 * @param firstEntranceIndex posición de los logos en la entrada escalonada de la pantalla.
 * @param entranceMillis tiempo transcurrido de la entrada escalonada.
 */
@Composable
fun Dock(
    appKeys: List<String>,
    onSelect: (index: Int) -> Unit,
    onReorder: (List<String>) -> Unit,
    modifier: Modifier = Modifier,
    firstEntranceIndex: Int = 0,
    entranceMillis: () -> Float = { Float.MAX_VALUE },
    appIconIds: Map<String, String?> = emptyMap(),
) {
    val haptics = LocalHapticFeedback.current
    val scope = rememberCoroutineScope()
    // Distancia entre dos logos vecinos: lo que se desplaza uno al intercambiarse.
    val slot = with(LocalDensity.current) { (ICON_SIZE + ICON_GAP).toPx() }

    // Orden mientras se arrastra (y hasta que el ViewModel confirma el nuevo); null = appKeys.
    var localOrder by remember { mutableStateOf<List<String>?>(null) }
    var draggedKey by remember { mutableStateOf<String?>(null) }
    var dragOffset by remember { mutableFloatStateOf(0f) }

    // Desplazamiento visual de cada logo: al intercambiarse, el vecino empieza donde estaba
    // y se desliza con un resorte hasta su nuevo hueco.
    val shifts = remember { HashMap<String, Animatable<Float, AnimationVector1D>>() }
    fun shiftOf(appKey: String) = shifts.getOrPut(appKey) { Animatable(0f) }

    val currentAppKeys by rememberUpdatedState(appKeys)
    val currentOnReorder by rememberUpdatedState(onReorder)
    val displayed = localOrder ?: appKeys

    // Tras soltar, se sigue mostrando el orden local hasta que el ViewModel confirma el nuevo
    // (así no parpadea el orden antiguo). Si mientras tanto cambian las apps, se descarta.
    SideEffect {
        val order = localOrder
        if (draggedKey == null && order != null && (order == appKeys || order.toSet() != appKeys.toSet())) {
            localOrder = null
        }
    }

    /** Mueve un desplazamiento a [from] al instante y lo anima hasta 0 (sin esperar al siguiente frame). */
    fun slideFrom(appKey: String, from: Float) {
        scope.launch(start = CoroutineStart.UNDISPATCHED) {
            val shift = shiftOf(appKey)
            shift.snapTo(from)
            shift.animateTo(0f, StDeskMotion.spatial())
        }
    }

    Row(
        horizontalArrangement = Arrangement.spacedBy(ICON_GAP),
        verticalAlignment = Alignment.CenterVertically,
        modifier = modifier
            .fillMaxHeight()
            // Fondo con forma pero sin recortar (sin clip): los iconos sobresalen de la barra.
            .background(StDeskColors.DockSurface, DockShape)
            .border(1.dp, StDeskColors.DockBorder, DockShape)
            .padding(horizontal = 25.dp),
    ) {
        displayed.forEachIndexed { index, appKey ->
            // key: cada logo conserva su estado (animaciones) aunque cambie de posición.
            key(appKey) {
                val isDragged = appKey == draggedKey
                val lift by animateFloatAsState(
                    targetValue = if (isDragged) 1f else 0f,
                    animationSpec = StDeskMotion.fastSpatial(),
                    label = "levantar",
                )
                val shift = shiftOf(appKey)

                AppLogo(
                    appKey = appKey,
                    appIconId = appIconIds[appKey],
                    modifier = Modifier
                        .staggeredEntrance(firstEntranceIndex + index, entranceMillis)
                        // El que se arrastra se dibuja por encima de sus vecinos.
                        .zIndex(if (isDragged) 1f else 0f)
                        .graphicsLayer {
                            translationX = shift.value + if (isDragged) dragOffset else 0f
                            // Al levantarlo crece un poco y proyecta sombra.
                            val scale = 1f + LIFTED_EXTRA_SCALE * lift
                            scaleX = scale
                            scaleY = scale
                            shadowElevation = LIFTED_ELEVATION.toPx() * lift
                            shape = CircleShape
                        }
                        // requiredSize: más alto que la barra (54 dp); sobresale por arriba y por abajo.
                        .requiredSize(ICON_SIZE)
                        .pointerInput(appKey) {
                            detectDragGesturesAfterLongPress(
                                onDragStart = {
                                    haptics.performHapticFeedback(HapticFeedbackType.LongPress)
                                    localOrder = localOrder ?: currentAppKeys
                                    draggedKey = appKey
                                    dragOffset = 0f
                                },
                                onDrag = { change, amount ->
                                    change.consume()
                                    dragOffset += amount.x
                                    val order = localOrder ?: return@detectDragGesturesAfterLongPress
                                    val from = order.indexOf(appKey)
                                    // Pasada la mitad del hueco vecino, se intercambian.
                                    val to = when {
                                        dragOffset > slot / 2 && from < order.lastIndex -> from + 1
                                        dragOffset < -slot / 2 && from > 0 -> from - 1
                                        else -> return@detectDragGesturesAfterLongPress
                                    }
                                    val neighbor = order[to]
                                    localOrder = order.toMutableList().apply { add(to, removeAt(from)) }
                                    // El arrastrado cambia de hueco: se compensa para que no salte bajo el dedo.
                                    dragOffset -= (to - from) * slot
                                    // El vecino pasa al hueco del arrastrado: sale desde donde estaba.
                                    slideFrom(neighbor, shiftOf(neighbor).value + (to - from) * slot)
                                    haptics.performHapticFeedback(HapticFeedbackType.TextHandleMove)
                                },
                                onDragEnd = {
                                    // Al soltar, vuelve con un resorte a su hueco.
                                    slideFrom(appKey, shiftOf(appKey).value + dragOffset)
                                    dragOffset = 0f
                                    draggedKey = null
                                    val order = localOrder
                                    if (order != null && order != currentAppKeys) currentOnReorder(order)
                                },
                                onDragCancel = {
                                    slideFrom(appKey, shiftOf(appKey).value + dragOffset)
                                    dragOffset = 0f
                                    draggedKey = null
                                },
                            )
                        }
                        .clickable(role = Role.Button) { onSelect(index) },
                )
            }
        }
    }
}

/** Botón cuadrado con el mismo fondo que el dock (bloquear, desconectar). */
@Composable
fun DockButton(
    icon: ImageVector,
    description: String,
    onClick: () -> Unit,
    modifier: Modifier = Modifier,
    iconTint: Color = StDeskColors.DockIcon,
) {
    Box(
        contentAlignment = Alignment.Center,
        modifier = modifier
            .size(DockHeight)
            .clip(DockShape)
            .background(StDeskColors.DockSurface)
            .border(1.dp, StDeskColors.DockBorder, DockShape)
            .clickable(role = Role.Button, onClick = onClick),
    ) {
        Icon(imageVector = icon, contentDescription = description, tint = iconTint)
    }
}

private val ICON_SIZE = 60.dp
private val ICON_GAP = 26.dp

/** Cuánto crece un logo al levantarlo para arrastrarlo. */
private const val LIFTED_EXTRA_SCALE = 0.18f
private val LIFTED_ELEVATION = 10.dp
