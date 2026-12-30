package io.github.chaucaaaron48.stdesk.ui.home

import androidx.compose.animation.animateColorAsState
import androidx.compose.animation.core.animateFloatAsState
import androidx.compose.animation.core.snap
import androidx.compose.foundation.Image
import androidx.compose.foundation.background
import androidx.compose.foundation.border
import androidx.compose.foundation.clickable
import androidx.compose.foundation.gestures.Orientation
import androidx.compose.foundation.interaction.MutableInteractionSource
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.PaddingValues
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.Spacer
import androidx.compose.foundation.layout.fillMaxHeight
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.offset
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.layout.width
import androidx.compose.foundation.lazy.LazyColumn
import androidx.compose.foundation.lazy.LazyListState
import androidx.compose.foundation.lazy.items
import androidx.compose.foundation.lazy.rememberLazyListState
import androidx.compose.foundation.shape.CircleShape
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.rounded.CallEnd
import androidx.compose.material.icons.rounded.Headset
import androidx.compose.material.icons.rounded.HeadsetOff
import androidx.compose.material.icons.rounded.Mic
import androidx.compose.material.icons.rounded.MicOff
import androidx.compose.material.icons.rounded.SignalCellularAlt
import androidx.compose.material.icons.rounded.SignalCellularAlt1Bar
import androidx.compose.material.icons.rounded.SignalCellularAlt2Bar
import androidx.compose.material3.Button
import androidx.compose.material3.ButtonDefaults
import androidx.compose.material3.Icon
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.remember
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.alpha
import androidx.compose.ui.draw.clip
import androidx.compose.ui.draw.drawWithContent
import androidx.compose.ui.geometry.CornerRadius
import androidx.compose.ui.geometry.Offset
import androidx.compose.ui.geometry.Size
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.graphics.asImageBitmap
import androidx.compose.ui.graphics.vector.ImageVector
import androidx.compose.ui.hapticfeedback.HapticFeedbackType
import androidx.compose.ui.layout.ContentScale
import androidx.compose.ui.platform.LocalHapticFeedback
import androidx.compose.ui.res.pluralStringResource
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.semantics.ProgressBarRangeInfo
import androidx.compose.ui.semantics.Role
import androidx.compose.ui.semantics.contentDescription
import androidx.compose.ui.semantics.progressBarRangeInfo
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.text.style.TextAlign
import androidx.compose.ui.text.style.TextOverflow
import androidx.compose.ui.tooling.preview.Preview
import androidx.compose.ui.unit.Dp
import androidx.compose.ui.unit.dp
import io.github.chaucaaaron48.stdesk.R
import io.github.chaucaaaron48.stdesk.data.protocol.AudioSession
import io.github.chaucaaaron48.stdesk.data.protocol.DiscordActions
import io.github.chaucaaaron48.stdesk.data.protocol.DiscordChannel
import io.github.chaucaaaron48.stdesk.data.protocol.DiscordConnectionState
import io.github.chaucaaaron48.stdesk.data.protocol.DiscordMember
import io.github.chaucaaaron48.stdesk.data.protocol.DiscordStatus
import io.github.chaucaaaron48.stdesk.data.protocol.DiscordVoice
import io.github.chaucaaaron48.stdesk.ui.common.glass
import io.github.chaucaaaron48.stdesk.ui.common.levelGestures
import io.github.chaucaaaron48.stdesk.ui.common.rememberArtwork
import io.github.chaucaaaron48.stdesk.ui.common.rememberLevelInput
import io.github.chaucaaaron48.stdesk.ui.common.sharedCardModifiers
import io.github.chaucaaaron48.stdesk.ui.theme.STDeskTheme
import io.github.chaucaaaron48.stdesk.ui.theme.StDeskColors
import io.github.chaucaaaron48.stdesk.ui.theme.StDeskMotion
import io.github.chaucaaaron48.stdesk.ui.theme.StDeskType

/**
 * Tarjeta de Discord en el carrusel: canal de voz, quién está (con un aro verde en quien
 * habla) y los botones de micrófono y auriculares. Al tocarla se abre el detalle, con el
 * volumen de cada persona.
 *
 * Si falta autorizar a STDesk en Discord, la tarjeta lo explica en lugar de la llamada.
 */
@Composable
fun DiscordCard(
    voice: DiscordVoice,
    enabled: Boolean,
    onOpen: () -> Unit,
    onToggleMute: () -> Unit,
    onToggleDeaf: () -> Unit,
    onLeave: () -> Unit,
    onRetry: () -> Unit,
    modifier: Modifier = Modifier,
) {
    val shared = sharedCardModifiers(DiscordVoice.APP_KEY, CardShape)
    val cardColor by artworkCardColor(DiscordVoice.APP_KEY, null)
    Box(
        modifier = modifier
            .then(shared.card)
            .size(MediaCardWidth, MediaCardHeight)
            .clip(CardShape)
            .background(cardColor)
            .border(1.dp, StDeskColors.CardBorder, CardShape)
            .clickable(onClick = onOpen),
    ) {
        AppLogo(
            appKey = DiscordVoice.APP_KEY,
            appIconId = voice.appIconId,
            modifier = Modifier.offset(x = 9.dp, y = 3.dp).then(shared.logo).size(CARD_LOGO_SIZE),
        )

        DiscordHeader(
            voice = voice,
            titleStyle = StDeskType.CardTitle,
            subtitleStyle = StDeskType.CardArtist,
            modifier = Modifier.padding(start = 84.dp, top = 12.dp, end = 16.dp),
        )

        if (voice.isConnected) {
            Column(
                verticalArrangement = Arrangement.spacedBy(8.dp),
                modifier = Modifier.padding(start = 21.dp, top = 88.dp, end = 21.dp),
            ) {
                MemberStrip(voice.members)
                val speaking = voice.members.filter { it.isSpeaking }
                if (speaking.isNotEmpty()) {
                    Text(
                        text = speaking.joinToString { it.name },
                        style = StDeskType.CardArtist,
                        color = StDeskColors.Speaking,
                        maxLines = 1,
                        overflow = TextOverflow.Ellipsis,
                    )
                }
            }

            VoiceButtons(
                voice = voice,
                enabled = enabled,
                size = CARD_TOGGLE_SIZE,
                onToggleMute = onToggleMute,
                onToggleDeaf = onToggleDeaf,
                onLeave = onLeave,
                modifier = Modifier
                    .align(Alignment.BottomCenter)
                    .padding(bottom = 22.dp),
            )
        } else {
            DiscordStatusMessage(
                voice = voice,
                enabled = enabled,
                onRetry = onRetry,
                modifier = Modifier
                    .align(Alignment.Center)
                    .padding(horizontal = 24.dp)
                    .padding(top = 40.dp),
            )
        }
    }
}

/**
 * Discord ampliado: a la izquierda, micrófono, auriculares y el volumen de la app Discord (su
 * barra del mezclador de Windows); a la derecha, cada persona con su volumen (0-200 %).
 *
 * @param audio volumen de Discord en el mezclador de Windows; null si no tiene sesión de audio.
 * @param onUserVolumeChange volumen de una persona, de 0 a [DiscordActions.MAX_USER_VOLUME].
 */
@Composable
fun DiscordDetail(
    voice: DiscordVoice,
    audio: AudioSession?,
    enabled: Boolean,
    onClose: () -> Unit,
    onToggleMute: () -> Unit,
    onToggleDeaf: () -> Unit,
    onLeave: () -> Unit,
    onRetry: () -> Unit,
    onUserVolumeChange: (userId: String, volume: Int) -> Unit,
    onInputVolumeChange: (Int) -> Unit,
    onVolumeChange: (Int) -> Unit,
    onToggleAppMute: () -> Unit,
    modifier: Modifier = Modifier,
) {
    val cardColor by artworkCardColor(DiscordVoice.APP_KEY, null)

    // Fondo que cierra al tocarlo, como en el detalle de las demás apps.
    Box(
        contentAlignment = Alignment.Center,
        modifier = modifier
            .fillMaxSize()
            .background(StDeskColors.PanelBackground.copy(alpha = DETAIL_SCRIM_ALPHA))
            .clickable(interactionSource = remember { MutableInteractionSource() }, indication = null, onClick = onClose),
    ) {
        val shared = sharedCardModifiers(DiscordVoice.APP_KEY, CardShape)
        Box(
            modifier = Modifier
                .then(shared.card)
                .size(DETAIL_WIDTH, DETAIL_HEIGHT)
                .clip(CardShape)
                .background(cardColor)
                .border(1.dp, StDeskColors.CardBorder, CardShape)
                // Absorbe los toques dentro de la tarjeta para que no la cierren.
                .clickable(interactionSource = remember { MutableInteractionSource() }, indication = null) {},
        ) {
            AppLogo(
                appKey = DiscordVoice.APP_KEY,
                appIconId = voice.appIconId,
                modifier = Modifier.offset(x = 20.dp, y = 7.dp).then(shared.logo).size(DETAIL_LOGO_SIZE),
            )

            DiscordHeader(
                voice = voice,
                titleStyle = StDeskType.DetailTitle,
                subtitleStyle = StDeskType.DetailArtist,
                modifier = Modifier.padding(start = 98.dp, top = 14.dp, end = 16.dp + RoundButtonSize),
            )

            CloseButton(
                description = stringResource(R.string.detail_close),
                onClick = onClose,
                modifier = Modifier
                    .align(Alignment.TopEnd)
                    .padding(top = RoundButtonEdgePadding, end = RoundButtonEdgePadding),
            )

            // Izquierda: tus controles, el volumen de tu micrófono y el de la app.
            Column(
                verticalArrangement = Arrangement.SpaceBetween,
                horizontalAlignment = Alignment.CenterHorizontally,
                modifier = Modifier
                    .padding(start = 29.dp, top = 100.dp, bottom = 32.dp)
                    .width(DETAIL_LEFT_WIDTH)
                    .fillMaxHeight(),
            ) {
                if (voice.isConnected) {
                    VoiceButtons(
                        voice = voice,
                        enabled = enabled,
                        size = DETAIL_TOGGLE_SIZE,
                        onToggleMute = onToggleMute,
                        onToggleDeaf = onToggleDeaf,
                        onLeave = onLeave,
                    )
                } else {
                    Spacer(Modifier.height(DETAIL_TOGGLE_SIZE))
                }
                if (voice.isConnected && voice.inputVolume != null) {
                    MicVolumeBar(
                        voice = voice,
                        enabled = enabled,
                        onVolumeChange = onInputVolumeChange,
                        onToggleMute = onToggleMute,
                    )
                }
                VolumeBar(
                    appName = displayName(DiscordVoice.APP_KEY),
                    audio = audio,
                    enabled = enabled,
                    onLevelChange = onVolumeChange,
                    onToggleMute = onToggleAppMute,
                )
            }

            // Derecha: las personas del canal.
            val membersState = rememberLazyListState()
            Box(
                modifier = Modifier
                    .padding(start = DETAIL_LEFT_WIDTH + 70.dp, top = 84.dp, end = 29.dp, bottom = 20.dp)
                    .fillMaxSize(),
            ) {
                when {
                    !voice.isConnected -> DiscordStatusMessage(
                        voice = voice,
                        enabled = enabled,
                        onRetry = onRetry,
                        modifier = Modifier.align(Alignment.Center),
                    )

                    voice.members.isEmpty() -> Text(
                        text = stringResource(R.string.discord_no_channel),
                        style = StDeskType.DetailArtist,
                        modifier = Modifier.align(Alignment.Center),
                    )

                    else -> LazyColumn(
                        state = membersState,
                        verticalArrangement = Arrangement.spacedBy(10.dp),
                        // Hueco a la derecha para la barra de desplazamiento.
                        contentPadding = PaddingValues(end = 16.dp),
                        modifier = Modifier.listScrollbar(membersState),
                    ) {
                        items(voice.members, key = { it.id }) { member ->
                            MemberRow(
                                member = member,
                                enabled = enabled,
                                onVolumeChange = { volume -> onUserVolumeChange(member.id, volume) },
                            )
                        }
                    }
                }
            }
        }
    }
}

/** Nombre del canal (o qué pasa con Discord), cuántas personas hay y la calidad de la conexión. */
@Composable
private fun DiscordHeader(
    voice: DiscordVoice,
    titleStyle: androidx.compose.ui.text.TextStyle,
    subtitleStyle: androidx.compose.ui.text.TextStyle,
    modifier: Modifier = Modifier,
) {
    Column(verticalArrangement = Arrangement.spacedBy(2.dp), modifier = modifier) {
        Text(
            text = voice.channel?.name?.takeIf { voice.isConnected } ?: displayName(DiscordVoice.APP_KEY),
            style = titleStyle,
            maxLines = 1,
            overflow = TextOverflow.Ellipsis,
        )
        if (voice.isConnected) {
            Row(verticalAlignment = Alignment.CenterVertically, horizontalArrangement = Arrangement.spacedBy(10.dp)) {
                Text(
                    text = if (voice.channel == null) {
                        stringResource(R.string.discord_no_channel)
                    } else {
                        pluralStringResource(R.plurals.discord_members, voice.members.size, voice.members.size)
                    },
                    style = subtitleStyle,
                    maxLines = 1,
                    overflow = TextOverflow.Ellipsis,
                    modifier = Modifier.weight(1f, fill = false),
                )
                ConnectionBadge(voice = voice, textStyle = subtitleStyle)
            }
        }
    }
}

/**
 * Calidad de la conexión de voz: barras de señal y el ping, en verde (bien), amarillo (regular)
 * o rojo (mal), como el indicador de Discord. No se muestra fuera de un canal.
 */
@Composable
private fun ConnectionBadge(voice: DiscordVoice, textStyle: androidx.compose.ui.text.TextStyle) {
    val ping = voice.ping
    val state = voice.connectionState
    val (icon, color) = when {
        state == DiscordConnectionState.CONNECTED && ping != null -> when {
            ping < GOOD_PING_MS -> Icons.Rounded.SignalCellularAlt to StDeskColors.ConnectionGood
            ping < MEDIUM_PING_MS -> Icons.Rounded.SignalCellularAlt2Bar to StDeskColors.ConnectionMedium
            else -> Icons.Rounded.SignalCellularAlt1Bar to StDeskColors.ConnectionBad
        }

        state == DiscordConnectionState.CONNECTING -> Icons.Rounded.SignalCellularAlt to StDeskColors.TextSecondary
        state == DiscordConnectionState.NO_ROUTE -> Icons.Rounded.SignalCellularAlt1Bar to StDeskColors.ConnectionBad
        // Fuera de un canal, o conectado pero aún sin ping medido: no se muestra nada.
        else -> return
    }
    val text = when (state) {
        DiscordConnectionState.CONNECTING -> stringResource(R.string.discord_connecting)
        DiscordConnectionState.NO_ROUTE -> stringResource(R.string.discord_no_route)
        else -> stringResource(R.string.discord_ping, ping ?: 0)
    }
    val description = stringResource(R.string.discord_connection, text)
    Row(
        verticalAlignment = Alignment.CenterVertically,
        horizontalArrangement = Arrangement.spacedBy(4.dp),
        modifier = Modifier.semantics(mergeDescendants = true) { contentDescription = description },
    ) {
        Icon(imageVector = icon, contentDescription = null, tint = color, modifier = Modifier.size(18.dp))
        Text(text = text, style = textStyle, color = color, maxLines = 1)
    }
}

/** Mientras no hay conexión con Discord: qué falta y, si falló la autorización, reintentar. */
@Composable
private fun DiscordStatusMessage(
    voice: DiscordVoice,
    enabled: Boolean,
    onRetry: () -> Unit,
    modifier: Modifier = Modifier,
) {
    val failed = voice.status == DiscordStatus.AUTHORIZATION_FAILED
    Column(
        horizontalAlignment = Alignment.CenterHorizontally,
        verticalArrangement = Arrangement.spacedBy(14.dp),
        modifier = modifier,
    ) {
        Text(
            text = stringResource(if (failed) R.string.discord_authorization_failed else R.string.discord_waiting_authorization),
            style = StDeskType.CardArtist,
            textAlign = TextAlign.Center,
        )
        if (failed) {
            Button(
                onClick = onRetry,
                enabled = enabled,
                colors = ButtonDefaults.buttonColors(containerColor = StDeskColors.Control, contentColor = Color.Black),
            ) {
                Text(stringResource(R.string.discord_retry))
            }
        }
    }
}

/**
 * Micrófono y auriculares (en rojo mientras están silenciados, como en Discord) y, si estás en
 * un canal, el botón rojo de colgar para salir de él.
 */
@Composable
private fun VoiceButtons(
    voice: DiscordVoice,
    enabled: Boolean,
    size: Dp,
    onToggleMute: () -> Unit,
    onToggleDeaf: () -> Unit,
    onLeave: () -> Unit,
    modifier: Modifier = Modifier,
) {
    // Ensordecido también silencia el micrófono (Discord lo hace así).
    val micOff = voice.isMuted || voice.isDeafened
    val inChannel = voice.channel != null
    Row(horizontalArrangement = Arrangement.spacedBy(size * if (inChannel) 0.4f else 0.6f), modifier = modifier) {
        VoiceToggleButton(
            icon = if (micOff) Icons.Rounded.MicOff else Icons.Rounded.Mic,
            description = stringResource(if (micOff) R.string.discord_unmute else R.string.discord_mute),
            isOff = micOff,
            enabled = enabled,
            size = size,
            onClick = onToggleMute,
        )
        VoiceToggleButton(
            icon = if (voice.isDeafened) Icons.Rounded.HeadsetOff else Icons.Rounded.Headset,
            description = stringResource(if (voice.isDeafened) R.string.discord_undeafen else R.string.discord_deafen),
            isOff = voice.isDeafened,
            enabled = enabled,
            size = size,
            onClick = onToggleDeaf,
        )
        if (inChannel) {
            VoiceToggleButton(
                icon = Icons.Rounded.CallEnd,
                description = stringResource(R.string.discord_leave),
                // Siempre rojo, como el botón de colgar de Discord.
                isOff = true,
                enabled = enabled,
                size = size,
                onClick = onLeave,
            )
        }
    }
}

/**
 * Barra fina a la derecha de la lista que indica cuánto se ve y que hay más personas arriba o
 * abajo. Solo aparece si la lista no cabe entera.
 */
private fun Modifier.listScrollbar(state: LazyListState): Modifier = drawWithContent {
    drawContent()
    val info = state.layoutInfo
    val visible = info.visibleItemsInfo
    if (visible.isEmpty() || !(state.canScrollForward || state.canScrollBackward)) return@drawWithContent

    // Alto medio de cada fila (con su separación) para estimar el alto de la lista entera.
    val itemSize = visible.sumOf { it.size } / visible.size.toFloat() + info.mainAxisItemSpacing
    val contentHeight = itemSize * info.totalItemsCount - info.mainAxisItemSpacing
    val viewport = (info.viewportEndOffset - info.viewportStartOffset).toFloat()
    val scrolled = state.firstVisibleItemIndex * itemSize + state.firstVisibleItemScrollOffset
    val maxScroll = (contentHeight - viewport).coerceAtLeast(1f)

    val width = SCROLLBAR_WIDTH.toPx()
    val radius = CornerRadius(width / 2)
    val thumbHeight = (viewport / contentHeight * size.height).coerceIn(SCROLLBAR_MIN_THUMB.toPx(), size.height)
    val thumbTop = (scrolled / maxScroll).coerceIn(0f, 1f) * (size.height - thumbHeight)
    val left = size.width - width

    drawRoundRect(StDeskColors.RoundButton, Offset(left, 0f), Size(width, size.height), radius)
    drawRoundRect(StDeskColors.TextSecondary, Offset(left, thumbTop), Size(width, thumbHeight), radius)
}

@Composable
private fun VoiceToggleButton(
    icon: ImageVector,
    description: String,
    isOff: Boolean,
    enabled: Boolean,
    size: Dp,
    onClick: () -> Unit,
) {
    val haptics = LocalHapticFeedback.current
    val background by animateColorAsState(
        targetValue = if (isOff) StDeskColors.MutedButton else StDeskColors.Control,
        animationSpec = StDeskMotion.fastEffects(),
        label = "fondoVoz",
    )
    val tint by animateColorAsState(
        targetValue = if (isOff) Color.White else Color.Black,
        animationSpec = StDeskMotion.fastEffects(),
        label = "iconoVoz",
    )
    Box(
        contentAlignment = Alignment.Center,
        modifier = Modifier
            .size(size)
            .alpha(if (enabled) 1f else DISABLED_ALPHA)
            .clip(CircleShape)
            .background(background)
            .clickable(enabled = enabled, role = Role.Button) {
                haptics.performHapticFeedback(HapticFeedbackType.LongPress)
                onClick()
            },
    ) {
        Icon(imageVector = icon, contentDescription = description, tint = tint, modifier = Modifier.size(size * 0.5f))
    }
}

/** Fila de caras del canal en la tarjeta pequeña; las que no caben se resumen en "+N". */
@Composable
private fun MemberStrip(members: List<DiscordMember>) {
    val shown = members.take(MAX_CARD_AVATARS)
    Row(horizontalArrangement = Arrangement.spacedBy(8.dp), verticalAlignment = Alignment.CenterVertically) {
        shown.forEach { member -> MemberAvatar(member, CARD_AVATAR_SIZE) }
        val hidden = members.size - shown.size
        if (hidden > 0) {
            Box(
                contentAlignment = Alignment.Center,
                modifier = Modifier
                    .size(CARD_AVATAR_SIZE)
                    .clip(CircleShape)
                    .background(StDeskColors.RoundButton),
            ) {
                Text(text = "+$hidden", style = StDeskType.CardArtist)
            }
        }
    }
}

/**
 * Foto de perfil de la persona o, si no tiene (o aún no ha llegado), su inicial en un círculo de
 * color (siempre el mismo para cada persona). Lleva un aro verde mientras habla y un pequeño
 * icono si tiene el micrófono o los auriculares apagados.
 */
@Composable
private fun MemberAvatar(member: DiscordMember, size: Dp) {
    val ring by animateColorAsState(
        targetValue = if (member.isSpeaking) StDeskColors.Speaking else Color.Transparent,
        animationSpec = StDeskMotion.fastEffects(),
        label = "habla",
    )
    val speakingDescription = stringResource(R.string.discord_speaking, member.name)
    val avatar = rememberArtwork(member.avatarId)
    val avatarImage = remember(avatar) { avatar?.bitmap?.asImageBitmap() }
    Box(
        modifier = Modifier
            .size(size)
            .semantics { contentDescription = if (member.isSpeaking) speakingDescription else member.name },
    ) {
        Box(
            contentAlignment = Alignment.Center,
            modifier = Modifier
                .fillMaxSize()
                .border(3.dp, ring, CircleShape)
                .padding(4.dp)
                .clip(CircleShape)
                .background(avatarColor(member.id)),
        ) {
            if (avatarImage != null) {
                Image(
                    bitmap = avatarImage,
                    // La descripción ya va en el contenedor (nombre y si habla).
                    contentDescription = null,
                    contentScale = ContentScale.Crop,
                    modifier = Modifier.fillMaxSize(),
                )
            } else {
                Text(
                    text = member.name.take(1).uppercase(),
                    style = MaterialTheme.typography.titleMedium,
                    color = Color.White,
                )
            }
        }

        val badge = when {
            member.isDeafened -> Icons.Rounded.HeadsetOff
            member.isMuted -> Icons.Rounded.MicOff
            else -> null
        }
        if (badge != null) {
            Icon(
                imageVector = badge,
                contentDescription = null,
                tint = Color.White,
                modifier = Modifier
                    .align(Alignment.BottomEnd)
                    .size(size * 0.38f)
                    .clip(CircleShape)
                    .background(StDeskColors.MutedButton)
                    .padding(2.dp),
            )
        }
    }
}

/** Una persona en el detalle: su cara, su nombre y (si no eres tú) su barra de volumen. */
@Composable
private fun MemberRow(member: DiscordMember, enabled: Boolean, onVolumeChange: (Int) -> Unit) {
    Row(verticalAlignment = Alignment.CenterVertically, horizontalArrangement = Arrangement.spacedBy(12.dp)) {
        MemberAvatar(member, DETAIL_AVATAR_SIZE)
        Column(verticalArrangement = Arrangement.spacedBy(4.dp), modifier = Modifier.weight(1f)) {
            Text(
                text = if (member.isSelf) "${member.name} (${stringResource(R.string.discord_you)})" else member.name,
                style = StDeskType.CardArtist,
                color = if (member.isSpeaking) StDeskColors.Speaking else StDeskColors.Text,
                maxLines = 1,
                overflow = TextOverflow.Ellipsis,
            )
            if (!member.isSelf) {
                UserVolumeBar(member = member, enabled = enabled, onVolumeChange = onVolumeChange)
            }
        }
    }
}

/**
 * Volumen de tu micrófono (0-100 %), con el mismo aspecto que la barra de volumen de la app. El
 * icono del micrófono lo silencia o lo activa, como el botón de arriba.
 */
@Composable
private fun MicVolumeBar(
    voice: DiscordVoice,
    enabled: Boolean,
    onVolumeChange: (Int) -> Unit,
    onToggleMute: () -> Unit,
) {
    val haptics = LocalHapticFeedback.current
    val maxLevel = DiscordActions.MAX_INPUT_VOLUME
    val levelInput = rememberLevelInput(serverLevel = voice.inputVolume, onLevelChange = onVolumeChange)
    val level = levelInput.displayedLevel(voice.inputVolume)
    val fillFraction by animateFloatAsState(
        targetValue = level / maxLevel.toFloat(),
        animationSpec = if (levelInput.isDragging) snap() else StDeskMotion.effects(),
        label = "volumenMicro",
    )
    val description = stringResource(R.string.discord_mic_volume)
    val micOff = voice.isMuted || voice.isDeafened

    Box(
        contentAlignment = Alignment.CenterStart,
        modifier = Modifier
            .fillMaxWidth()
            .height(MIC_VOLUME_HEIGHT)
            .alpha(if (enabled) 1f else DISABLED_ALPHA)
            .clip(MicVolumeShape)
            .glass(MicVolumeShape)
            .semantics {
                contentDescription = description
                progressBarRangeInfo = ProgressBarRangeInfo(level.toFloat(), 0f..maxLevel.toFloat())
            }
            .levelGestures(levelInput, enabled = enabled, orientation = Orientation.Horizontal, maxLevel = maxLevel),
    ) {
        Box(
            modifier = Modifier
                .fillMaxHeight()
                .fillMaxWidth(fillFraction)
                .background(StDeskColors.GlassVolumeFill),
        )
        Icon(
            imageVector = if (micOff) Icons.Rounded.MicOff else Icons.Rounded.Mic,
            contentDescription = stringResource(if (micOff) R.string.discord_unmute else R.string.discord_mute),
            tint = StDeskColors.Text,
            modifier = Modifier
                .padding(start = 4.dp)
                .size(MIC_ICON_SIZE)
                .clip(CircleShape)
                .clickable(enabled = enabled, role = Role.Button) {
                    haptics.performHapticFeedback(HapticFeedbackType.LongPress)
                    onToggleMute()
                }
                .padding(6.dp),
        )
        Text(
            text = "$level %",
            style = MaterialTheme.typography.labelMedium,
            color = StDeskColors.Text,
            modifier = Modifier
                .align(Alignment.CenterEnd)
                .padding(end = 10.dp),
        )
    }
}

/**
 * Volumen con el que oyes a una persona, de 0 a 200 % (como el control de Discord). Una marca
 * fina señala el 100 %, el volumen normal.
 */
@Composable
private fun UserVolumeBar(member: DiscordMember, enabled: Boolean, onVolumeChange: (Int) -> Unit) {
    val levelInput = rememberLevelInput(serverLevel = member.volume, onLevelChange = onVolumeChange)
    val level = levelInput.displayedLevel(member.volume)
    val maxLevel = DiscordActions.MAX_USER_VOLUME
    val fillFraction by animateFloatAsState(
        targetValue = level / maxLevel.toFloat(),
        animationSpec = if (levelInput.isDragging) snap() else StDeskMotion.effects(),
        label = "volumenPersona",
    )
    val description = stringResource(R.string.discord_user_volume, member.name)

    Box(
        contentAlignment = Alignment.CenterStart,
        modifier = Modifier
            .fillMaxWidth()
            .height(USER_VOLUME_HEIGHT)
            .alpha(if (enabled) 1f else DISABLED_ALPHA)
            .clip(UserVolumeShape)
            .glass(UserVolumeShape)
            .semantics {
                contentDescription = description
                progressBarRangeInfo = ProgressBarRangeInfo(level.toFloat(), 0f..maxLevel.toFloat())
            }
            .levelGestures(levelInput, enabled = enabled, orientation = Orientation.Horizontal, maxLevel = maxLevel),
    ) {
        Box(
            modifier = Modifier
                .fillMaxHeight()
                .fillMaxWidth(fillFraction)
                .background(StDeskColors.GlassVolumeFill),
        )
        // Marca del 100 %: justo en la mitad.
        Box(
            modifier = Modifier
                .fillMaxWidth(0.5f)
                .fillMaxHeight(),
            contentAlignment = Alignment.CenterEnd,
        ) {
            Box(
                Modifier
                    .width(2.dp)
                    .fillMaxHeight(0.6f)
                    .background(StDeskColors.TextSecondary),
            )
        }
        Text(
            text = "$level %",
            style = MaterialTheme.typography.labelMedium,
            color = StDeskColors.Text,
            modifier = Modifier
                .align(Alignment.CenterEnd)
                .padding(end = 8.dp),
        )
    }
}

/** Color de fondo de la cara de una persona: siempre el mismo para el mismo id. */
private fun avatarColor(userId: String): Color = AVATAR_COLORS[Math.floorMod(userId.hashCode(), AVATAR_COLORS.size)]

private val AVATAR_COLORS = listOf(
    Color(0xFF5865F2),
    Color(0xFF3BA55C),
    Color(0xFFFAA61A),
    Color(0xFFED4245),
    Color(0xFFEB459E),
    Color(0xFF747F8D),
)

private val CARD_LOGO_SIZE = 62.dp
private val CARD_TOGGLE_SIZE = 64.dp
private val CARD_AVATAR_SIZE = 44.dp
private const val MAX_CARD_AVATARS = 5

// Mismas medidas que el detalle de las demás apps.
private val DETAIL_WIDTH = 858.dp
private val DETAIL_HEIGHT = 350.dp
private val DETAIL_LOGO_SIZE = 62.dp
private val DETAIL_LEFT_WIDTH = 340.dp
private val DETAIL_TOGGLE_SIZE = 80.dp
private val DETAIL_AVATAR_SIZE = 44.dp
private val USER_VOLUME_HEIGHT = 28.dp
private val MIC_VOLUME_HEIGHT = 39.dp
private val MIC_ICON_SIZE = 36.dp

/** Formas de las barras de volumen (micrófono y por persona); también las usa su cristal. */
private val MicVolumeShape = RoundedCornerShape(10.dp)
private val UserVolumeShape = RoundedCornerShape(8.dp)

/** Ping (ms) por debajo del cual la conexión es buena o regular, como los colores de Discord. */
private const val GOOD_PING_MS = 100
private const val MEDIUM_PING_MS = 250

private val SCROLLBAR_WIDTH = 4.dp
private val SCROLLBAR_MIN_THUMB = 24.dp
private const val DETAIL_SCRIM_ALPHA = 0.72f
private const val DISABLED_ALPHA = 0.4f

private val PreviewVoice = DiscordVoice(
    status = DiscordStatus.CONNECTED,
    isMuted = true,
    inputVolume = 80,
    connectionState = DiscordConnectionState.CONNECTED,
    ping = 42,
    channel = DiscordChannel("c1", "General"),
    members = listOf(
        DiscordMember("me", "aaron", isMuted = true, isSelf = true),
        DiscordMember("u2", "Capi", volume = 150, isSpeaking = true),
        DiscordMember("u3", "Zoe", isDeafened = true),
    ),
)

@Preview(widthDp = 380, heightDp = 320)
@Composable
private fun DiscordCardPreview() {
    STDeskTheme {
        Box(Modifier.background(StDeskColors.Background).padding(12.dp)) {
            DiscordCard(PreviewVoice, enabled = true, onOpen = {}, onToggleMute = {}, onToggleDeaf = {}, onLeave = {}, onRetry = {})
        }
    }
}

@Preview(widthDp = 916, heightDp = 412)
@Composable
private fun DiscordDetailPreview() {
    STDeskTheme {
        DiscordDetail(
            voice = PreviewVoice,
            audio = AudioSession(app = "Discord", level = 80),
            enabled = true,
            onClose = {},
            onToggleMute = {},
            onToggleDeaf = {},
            onLeave = {},
            onRetry = {},
            onUserVolumeChange = { _, _ -> },
            onInputVolumeChange = {},
            onVolumeChange = {},
            onToggleAppMute = {},
        )
    }
}
