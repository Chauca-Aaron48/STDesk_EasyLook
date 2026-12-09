package io.github.chaucaaaron48.stdesk.ui.common

import androidx.compose.animation.AnimatedVisibilityScope
import androidx.compose.animation.BoundsTransform
import androidx.compose.animation.ExperimentalSharedTransitionApi
import androidx.compose.animation.SharedTransitionScope
import androidx.compose.animation.SharedTransitionScope.OverlayClip
import androidx.compose.animation.SharedTransitionScope.ResizeMode.Companion.RemeasureToBounds
import androidx.compose.animation.fadeIn
import androidx.compose.animation.fadeOut
import androidx.compose.runtime.Composable
import androidx.compose.runtime.compositionLocalOf
import androidx.compose.ui.Modifier
import androidx.compose.ui.graphics.Shape
import io.github.chaucaaaron48.stdesk.ui.theme.StDeskMotion

/**
 * Escenario de la animación tarjeta ↔ detalle. Lo pone HomeScreen; en las previews no
 * existe y los elementos se dibujan sin animar.
 *
 * CompositionLocal: un valor que se hereda por el árbol de la UI sin pasarlo como
 * parámetro en cada función (parecido a una variable de contexto).
 */
@OptIn(ExperimentalSharedTransitionApi::class)
val LocalSharedTransitionScope = compositionLocalOf<SharedTransitionScope?> { null }

/** Lado de la animación (tarjeta o detalle) en el que se dibuja un elemento. */
val LocalAnimatedVisibilityScope = compositionLocalOf<AnimatedVisibilityScope?> { null }

/**
 * Modificadores de los elementos que viajan de la tarjeta al detalle: el fondo de la
 * tarjeta cambia de tamaño y la carátula y el logo se desplazan a su nueva posición.
 */
class SharedCardModifiers(val card: Modifier, val artwork: Modifier, val logo: Modifier)

/**
 * Crea los modificadores para la app [appKey]. Tarjeta y detalle usan las mismas
 * claves, y así Compose sabe qué elemento de una corresponde a cuál de la otra.
 */
@OptIn(ExperimentalSharedTransitionApi::class)
@Composable
fun sharedCardModifiers(appKey: String, cardShape: Shape): SharedCardModifiers {
    val sharedScope = LocalSharedTransitionScope.current
    val visibilityScope = LocalAnimatedVisibilityScope.current
    if (sharedScope == null || visibilityScope == null) {
        return SharedCardModifiers(Modifier, Modifier, Modifier)
    }

    with(sharedScope) {
        return SharedCardModifiers(
            // sharedBounds: el contenido de la tarjeta y el del detalle son distintos, así
            // que se funden mientras el fondo crece.
            card = Modifier.sharedBounds(
                sharedContentState = rememberSharedContentState("card-$appKey"),
                animatedVisibilityScope = visibilityScope,
                enter = fadeIn(StDeskMotion.effects()),
                exit = fadeOut(StDeskMotion.fastEffects()),
                boundsTransform = SpatialBoundsTransform,
                resizeMode = RemeasureToBounds,
                clipInOverlayDuringTransition = OverlayClip(cardShape),
            ),
            // sharedElement: es el mismo elemento en los dos lados; solo se mueve y escala.
            artwork = Modifier.sharedElement(
                sharedContentState = rememberSharedContentState("artwork-$appKey"),
                animatedVisibilityScope = visibilityScope,
                boundsTransform = SpatialBoundsTransform,
            ),
            logo = Modifier.sharedElement(
                sharedContentState = rememberSharedContentState("logo-$appKey"),
                animatedVisibilityScope = visibilityScope,
                boundsTransform = SpatialBoundsTransform,
            ),
        )
    }
}

/** Posición y tamaño de los elementos compartidos: resorte con un pequeño rebote. */
@OptIn(ExperimentalSharedTransitionApi::class)
private val SpatialBoundsTransform = BoundsTransform { _, _ -> StDeskMotion.spatial() }
