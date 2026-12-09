package io.github.chaucaaaron48.stdesk.ui.common

import androidx.compose.foundation.background
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.ColumnScope
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxHeight
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.imePadding
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.safeDrawingPadding
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.foundation.verticalScroll
import androidx.compose.material3.LocalContentColor
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.CompositionLocalProvider
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clip
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.text.TextStyle
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import io.github.chaucaaaron48.stdesk.R
import io.github.chaucaaaron48.stdesk.ui.theme.AbrilFatface
import io.github.chaucaaaron48.stdesk.ui.theme.StDeskColors

/**
 * Plantilla de las pantallas previas al deck (permiso, conexión), en horizontal:
 * el nombre de la app a la izquierda, con la fuente del reloj, y a la derecha una
 * tarjeta con el contenido.
 *
 * El contenido se puede desplazar: con el teclado abierto en horizontal queda muy
 * poco alto disponible.
 */
@Composable
fun BrandedLayout(modifier: Modifier = Modifier, content: @Composable ColumnScope.() -> Unit) {
    Row(
        verticalAlignment = Alignment.CenterVertically,
        modifier = modifier
            .fillMaxSize()
            .background(StDeskColors.Background)
            .safeDrawingPadding()
            .padding(horizontal = 33.dp, vertical = 16.dp),
    ) {
        Box(contentAlignment = Alignment.Center, modifier = Modifier.weight(1f)) {
            Text(
                text = stringResource(R.string.app_name),
                style = TextStyle(fontFamily = AbrilFatface, fontSize = 96.sp, color = StDeskColors.Text),
            )
        }
        Column(
            verticalArrangement = Arrangement.spacedBy(14.dp, Alignment.CenterVertically),
            horizontalAlignment = Alignment.CenterHorizontally,
            modifier = Modifier
                .weight(1f)
                .fillMaxHeight()
                .imePadding()
                .clip(RoundedCornerShape(30.dp))
                .background(StDeskColors.CardPurple)
                .verticalScroll(rememberScrollState())
                .padding(28.dp),
        ) {
            // Color de texto por defecto del contenido (sin un Scaffold alrededor, sería negro).
            CompositionLocalProvider(LocalContentColor provides StDeskColors.Text) {
                content()
            }
        }
    }
}
