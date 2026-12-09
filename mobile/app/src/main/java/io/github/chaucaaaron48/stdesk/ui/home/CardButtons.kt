package io.github.chaucaaaron48.stdesk.ui.home

import androidx.compose.animation.animateColorAsState
import androidx.compose.foundation.background
import androidx.compose.foundation.clickable
import androidx.compose.foundation.interaction.MutableInteractionSource
import androidx.compose.foundation.interaction.collectIsPressedAsState
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.shape.CircleShape
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.rounded.Close
import androidx.compose.material.icons.rounded.PictureInPictureAlt
import androidx.compose.material3.Icon
import androidx.compose.material3.ripple
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.remember
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clip
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.graphics.vector.ImageVector
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.semantics.Role
import androidx.compose.ui.unit.dp
import io.github.chaucaaaron48.stdesk.R
import io.github.chaucaaaron48.stdesk.ui.theme.StDeskColors
import io.github.chaucaaaron48.stdesk.ui.theme.StDeskMotion

/**
 * Botón de imagen en imagen de la tarjeta de un navegador, como el del panel multimedia de
 * Brave o Chrome. Solo se muestra cuando ese navegador tiene una ventana flotante abierta
 * en el PC; al pulsarlo, su vídeo se ve en el teléfono.
 */
@Composable
fun PipButton(onClick: () -> Unit, modifier: Modifier = Modifier) {
    RoundIconButton(
        icon = Icons.Rounded.PictureInPictureAlt,
        description = stringResource(R.string.pip_open),
        onClick = onClick,
        modifier = modifier,
    )
}

/**
 * Botón de cerrar de las pantallas que se abren encima de la Home (detalle de una tarjeta,
 * vídeo de imagen en imagen). Siempre va arriba a la derecha y se pone rojo al presionarlo.
 */
@Composable
fun CloseButton(description: String, onClick: () -> Unit, modifier: Modifier = Modifier) {
    RoundIconButton(
        icon = Icons.Rounded.Close,
        description = description,
        onClick = onClick,
        modifier = modifier,
        pressedColor = StDeskColors.CloseButtonPressed,
    )
}

/**
 * Botón redondo para las esquinas de una pantalla. Todos comparten tamaño y estilo para que
 * se vean iguales en cualquier sitio.
 *
 * @param pressedColor color de fondo mientras se presiona; null = el mismo fondo, con la onda
 * habitual de Material.
 */
@Composable
private fun RoundIconButton(
    icon: ImageVector,
    description: String,
    onClick: () -> Unit,
    modifier: Modifier = Modifier,
    pressedColor: Color? = null,
) {
    val interactionSource = remember { MutableInteractionSource() }
    val isPressed by interactionSource.collectIsPressedAsState()
    val showPressed = isPressed && pressedColor != null
    val background by animateColorAsState(
        targetValue = if (showPressed && pressedColor != null) pressedColor else StDeskColors.RoundButton,
        animationSpec = StDeskMotion.fastEffects(),
        label = "fondoBoton",
    )
    val iconTint by animateColorAsState(
        targetValue = if (showPressed) Color.White else StDeskColors.Control,
        animationSpec = StDeskMotion.fastEffects(),
        label = "iconoBoton",
    )

    Box(
        contentAlignment = Alignment.Center,
        modifier = modifier
            .size(RoundButtonSize)
            .clip(CircleShape)
            .background(background)
            .clickable(
                interactionSource = interactionSource,
                // Con color propio al presionar, la onda sobra.
                indication = if (pressedColor == null) ripple() else null,
                role = Role.Button,
                onClick = onClick,
            ),
    ) {
        Icon(
            imageVector = icon,
            contentDescription = description,
            tint = iconTint,
            modifier = Modifier.size(RoundButtonIconSize),
        )
    }
}

/** 48 dp: el tamaño táctil mínimo que recomienda Android, cómodo para el dedo. */
val RoundButtonSize = 48.dp

private val RoundButtonIconSize = 26.dp

/** Separación desde el borde de la pantalla o tarjeta a la que van los botones de esquina. */
val RoundButtonEdgePadding = 16.dp
