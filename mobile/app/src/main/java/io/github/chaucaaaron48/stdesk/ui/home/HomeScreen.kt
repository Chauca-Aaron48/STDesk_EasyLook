package io.github.chaucaaaron48.stdesk.ui.home

import androidx.activity.compose.PredictiveBackHandler
import androidx.compose.animation.AnimatedContent
import androidx.compose.animation.AnimatedVisibility
import androidx.compose.animation.Crossfade
import androidx.compose.animation.ExperimentalSharedTransitionApi
import androidx.compose.animation.SharedTransitionLayout
import androidx.compose.animation.core.Animatable
import androidx.compose.animation.core.LinearEasing
import androidx.compose.animation.core.SeekableTransitionState
import androidx.compose.animation.core.Transition
import androidx.compose.animation.core.animateFloat
import androidx.compose.animation.core.rememberTransition
import androidx.compose.animation.core.tween
import androidx.compose.animation.fadeIn
import androidx.compose.animation.fadeOut
import androidx.compose.animation.slideInVertically
import androidx.compose.animation.slideOutVertically
import androidx.compose.animation.togetherWith
import androidx.compose.foundation.background
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.PaddingValues
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.Spacer
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.layout.width
import androidx.compose.foundation.lazy.LazyListState
import androidx.compose.foundation.lazy.LazyRow
import androidx.compose.foundation.lazy.itemsIndexed
import androidx.compose.foundation.lazy.rememberLazyListState
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.automirrored.filled.Logout
import androidx.compose.material.icons.filled.Lock
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.SnackbarHost
import androidx.compose.material3.SnackbarHostState
import androidx.compose.material3.Surface
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.CompositionLocalProvider
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableIntStateOf
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.rememberCoroutineScope
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.graphics.graphicsLayer
import androidx.compose.ui.input.pointer.PointerEventPass
import androidx.compose.ui.input.pointer.pointerInput
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.text.style.TextAlign
import androidx.compose.ui.unit.dp
import io.github.chaucaaaron48.stdesk.R
import io.github.chaucaaaron48.stdesk.data.artwork.ArtworkLoader
import io.github.chaucaaaron48.stdesk.data.connection.ConnectionState
import io.github.chaucaaaron48.stdesk.data.protocol.AudioActions
import io.github.chaucaaaron48.stdesk.data.protocol.DiscordActions
import io.github.chaucaaaron48.stdesk.data.protocol.MediaActions
import io.github.chaucaaaron48.stdesk.data.protocol.ProtocolCodec
import io.github.chaucaaaron48.stdesk.data.protocol.SOURCE_ARGUMENT
import io.github.chaucaaaron48.stdesk.data.protocol.Topics
import io.github.chaucaaaron48.stdesk.data.protocol.sortedByOrder
import io.github.chaucaaaron48.stdesk.data.video.VideoStreamClient
import io.github.chaucaaaron48.stdesk.ui.DeckUiState
import io.github.chaucaaaron48.stdesk.ui.common.ArtworkSource
import io.github.chaucaaaron48.stdesk.ui.common.ENTRANCE_TOTAL_MILLIS
import io.github.chaucaaaron48.stdesk.ui.common.ImmersiveMode
import io.github.chaucaaaron48.stdesk.ui.common.KeepScreenOn
import io.github.chaucaaaron48.stdesk.ui.common.LocalAnimatedVisibilityScope
import io.github.chaucaaaron48.stdesk.ui.common.LocalArtworkSource
import io.github.chaucaaaron48.stdesk.ui.common.LocalSharedTransitionScope
import io.github.chaucaaaron48.stdesk.ui.common.connectionLabel
import io.github.chaucaaaron48.stdesk.ui.common.staggeredEntrance
import io.github.chaucaaaron48.stdesk.ui.pip.PipPlayerScreen
import io.github.chaucaaaron48.stdesk.ui.theme.StDeskColors
import io.github.chaucaaaron48.stdesk.ui.theme.StDeskMotion
import kotlin.coroutines.cancellation.CancellationException
import kotlinx.coroutines.delay
import kotlinx.coroutines.launch
import kotlinx.serialization.json.JsonObject
import kotlinx.serialization.json.buildJsonObject
import kotlinx.serialization.json.put

/** Tiempo sin tocar la pantalla tras el que aparece el reloj. */
private const val INACTIVITY_TIMEOUT_MILLIS = 45_000L

/** El reloj entra despacio (es un salvapantallas) y sale rápido (el usuario quiere volver ya). */
private const val CLOCK_ENTER_MILLIS = 800

/** Desenfoque y escala del carrusel mientras el detalle está abierto encima. */
private const val BACKDROP_SCALE = 0.94f

/**
 * Pantalla principal: una tarjeta por cada app que suena en el PC (carrusel), el dock
 * con sus logos y los botones de bloquear y desconectar.
 *
 * Las tarjetas salen solas del topic "media.sessions": si mañana abres VLC, aparece
 * su tarjeta sin tocar nada en el PC.
 *
 * @param appOrder orden de las apps elegido por el usuario (appKey).
 * @param onReorder se llama al reordenar los logos del dock.
 */
@OptIn(ExperimentalSharedTransitionApi::class)
@Composable
fun HomeScreen(
    state: DeckUiState,
    appOrder: List<String>,
    artworkLoader: ArtworkLoader,
    videoStreamClient: VideoStreamClient,
    onInvoke: (action: String, args: JsonObject?) -> Unit,
    onReorder: (List<String>) -> Unit,
    onDisconnect: () -> Unit,
    onErrorShown: () -> Unit,
    modifier: Modifier = Modifier,
) {
    KeepScreenOn()
    ImmersiveMode()

    val topics = state.deck.topics
    val mediaTopic = topics[Topics.MEDIA_SESSIONS]
    val audioTopic = topics[Topics.AUDIO_SESSIONS]
    // remember(claves): solo se vuelve a calcular cuando cambia el topic o el orden.
    val sessions = remember(mediaTopic, appOrder) {
        mediaTopic?.let(ProtocolCodec::decodeMediaSessions)?.byApp().orEmpty().sortedByOrder(appOrder)
    }
    val audio = remember(audioTopic) { audioTopic?.let(ProtocolCodec::decodeAudioSessions) }
    val discordTopic = topics[Topics.DISCORD_VOICE]
    val discord = remember(discordTopic) { discordTopic?.let(ProtocolCodec::decodeDiscordVoice) }
    // Tarjetas del carrusel: las apps que suenan y, si está abierto, Discord.
    val items = remember(sessions, discord, appOrder) { homeItems(sessions, discord, appOrder) }
    // Ventana flotante del navegador abierta en el PC; null si no hay ninguna.
    val pipTopic = topics[Topics.PIP_WINDOW]
    val pip = remember(pipTopic) { pipTopic?.let(ProtocolCodec::decodePipWindow)?.takeIf { it.isOpen } }
    val enabled = state.connection is ConnectionState.Connected

    // Estado de la pantalla. rememberSaveable lo conserva aunque Android recree la Activity.
    var openAppKey by rememberSaveable { mutableStateOf<String?>(null) }
    var isLocked by rememberSaveable { mutableStateOf(false) }
    var isPipPlayerOpen by rememberSaveable { mutableStateOf(false) }

    // Si se cierra la ventana flotante en el PC, el reproductor se cierra solo.
    LaunchedEffect(pip) {
        if (pip == null) isPipPlayerOpen = false
    }

    // Cada toque reinicia la cuenta atrás del reloj (LaunchedEffect se relanza al cambiar la clave).
    // Mientras se ve el vídeo, el reloj no aparece.
    var touchCount by remember { mutableIntStateOf(0) }
    LaunchedEffect(isLocked, touchCount, isPipPlayerOpen) {
        if (!isLocked && !isPipPlayerOpen) {
            delay(INACTIVITY_TIMEOUT_MILLIS)
            isLocked = true
        }
    }

    // Entrada escalonada: milisegundos desde que se abrió la pantalla.
    val entrance = remember { Animatable(0f) }
    LaunchedEffect(Unit) {
        entrance.animateTo(ENTRANCE_TOTAL_MILLIS.toFloat(), tween(ENTRANCE_TOTAL_MILLIS, easing = LinearEasing))
    }
    val entranceMillis = { entrance.value }

    // Todas las acciones de una tarjeta van dirigidas a su app con el argumento "source".
    fun invokeFor(appKey: String, action: String) =
        onInvoke(action, buildJsonObject { put(SOURCE_ARGUMENT, appKey) })

    // Barra de volumen de una app en el mezclador de Windows.
    fun setAppVolume(appKey: String, level: Int) = onInvoke(
        AudioActions.SET_VOLUME,
        buildJsonObject {
            put(SOURCE_ARGUMENT, appKey)
            put(AudioActions.LEVEL_ARGUMENT, level)
        },
    )

    // ── Detalle ─────────────────────────────────────────────────────────────
    // Tarjeta ampliada. Si la app deja de sonar (o se cierra Discord) mientras está abierta,
    // se cierra sola.
    val detailKey = items.firstOrNull { it.appKey == openAppKey }?.appKey
    LaunchedEffect(detailKey) {
        if (detailKey == null) openAppKey = null
    }

    // SeekableTransitionState: una transición que, además de animarse sola, se puede
    // "rebobinar" a mano. Así el gesto atrás de Android cierra el detalle siguiendo el dedo.
    val detailState = remember { SeekableTransitionState(detailKey) }
    LaunchedEffect(detailKey) { detailState.animateTo(detailKey) }
    val detailTransition = rememberTransition(detailState, label = "detalle")
    val scope = rememberCoroutineScope()

    // Atrás predictivo (Android 14+): mientras se desliza desde el borde, el detalle encoge
    // hacia su tarjeta; al soltar se cierra, y si el gesto se cancela vuelve a abrirse.
    PredictiveBackHandler(enabled = detailKey != null) { backEvents ->
        val closingKey = detailKey
        try {
            backEvents.collect { event -> detailState.seekTo(event.progress, targetState = null) }
            openAppKey = null
        } catch (exception: CancellationException) {
            scope.launch { detailState.animateTo(closingKey) }
            throw exception
        }
    }

    val httpBaseUrl = state.deck.httpBaseUrl
    val artworkSource = remember(artworkLoader, httpBaseUrl) { httpBaseUrl?.let { ArtworkSource(artworkLoader, it) } }

    CompositionLocalProvider(LocalArtworkSource provides artworkSource) {
        Box(
            modifier = modifier
                .fillMaxSize()
                .background(StDeskColors.PanelBackground)
                .onAnyTouch { touchCount++ },
        ) {
            if (state.deck.isProtocolSupported) {
                // SharedTransitionLayout: al abrir una tarjeta, su fondo crece hasta el detalle y
                // la carátula y el logo viajan a su nueva posición. Al cerrar, lo contrario.
                SharedTransitionLayout(Modifier.fillMaxSize()) {
                    CompositionLocalProvider(LocalSharedTransitionScope provides this) {
                        // El carrusel se queda detrás, algo más pequeño.
                        val backdropScale by detailTransition.animateFloat(
                            transitionSpec = { StDeskMotion.spatial() },
                            label = "alejar",
                        ) { if (it != null) BACKDROP_SCALE else 1f }

                        HomeContent(
                            items = items,
                            detailTransition = detailTransition,
                            enabled = enabled,
                            entranceMillis = entranceMillis,
                            onOpen = { openAppKey = it },
                            onInvoke = ::invokeFor,
                            onInvokeDiscord = { action -> onInvoke(action, null) },
                            onReorder = onReorder,
                            pipAppKey = pip?.sourceApp,
                            onOpenPip = { isPipPlayerOpen = true },
                            onLock = { isLocked = true },
                            onDisconnect = onDisconnect,
                            modifier = Modifier
                                .graphicsLayer {
                                    scaleX = backdropScale
                                    scaleY = backdropScale
                                },
                        )

                        detailTransition.AnimatedContent(
                            transitionSpec = {
                                (fadeIn(StDeskMotion.effects()) togetherWith fadeOut(StDeskMotion.fastEffects())).using(null)
                            },
                            modifier = Modifier.fillMaxSize(),
                        ) { appKey ->
                            // Mientras se cierra, la app puede haber dejado de sonar: entonces no
                            // hay nada que dibujar en este lado.
                            val item = items.firstOrNull { it.appKey == appKey }
                            val session = (item as? HomeItem.Media)?.session
                            if (appKey != null && item is HomeItem.Discord) {
                                CompositionLocalProvider(LocalAnimatedVisibilityScope provides this) {
                                    DiscordDetail(
                                        voice = item.voice,
                                        audio = audio?.find(appKey),
                                        enabled = enabled,
                                        onClose = { openAppKey = null },
                                        onToggleMute = { onInvoke(DiscordActions.TOGGLE_MUTE, null) },
                                        onToggleDeaf = { onInvoke(DiscordActions.TOGGLE_DEAF, null) },
                                        onLeave = { onInvoke(DiscordActions.LEAVE_CHANNEL, null) },
                                        onRetry = { onInvoke(DiscordActions.RETRY, null) },
                                        onUserVolumeChange = { userId, volume ->
                                            onInvoke(
                                                DiscordActions.SET_USER_VOLUME,
                                                buildJsonObject {
                                                    put(DiscordActions.USER_ID_ARGUMENT, userId)
                                                    put(DiscordActions.VOLUME_ARGUMENT, volume)
                                                },
                                            )
                                        },
                                        onInputVolumeChange = { volume ->
                                            onInvoke(
                                                DiscordActions.SET_INPUT_VOLUME,
                                                buildJsonObject { put(DiscordActions.VOLUME_ARGUMENT, volume) },
                                            )
                                        },
                                        onVolumeChange = { level -> setAppVolume(appKey, level) },
                                        onToggleAppMute = { invokeFor(appKey, AudioActions.TOGGLE_MUTE) },
                                    )
                                }
                            } else if (appKey != null && session != null) {
                                CompositionLocalProvider(LocalAnimatedVisibilityScope provides this) {
                                    MediaDetail(
                                        session = session,
                                        audio = audio?.find(appKey),
                                        enabled = enabled,
                                        onClose = { openAppKey = null },
                                        onPrevious = { invokeFor(appKey, MediaActions.PREVIOUS) },
                                        onPlayPause = { invokeFor(appKey, MediaActions.PLAY_PAUSE) },
                                        onNext = { invokeFor(appKey, MediaActions.NEXT) },
                                        onVolumeChange = { level -> setAppVolume(appKey, level) },
                                        onToggleMute = { invokeFor(appKey, AudioActions.TOGGLE_MUTE) },
                                        onOpenPip = { isPipPlayerOpen = true }.takeIf { appKey == pip?.sourceApp },
                                    )
                                }
                            }
                        }
                    }
                }
            } else {
                HomeMessage(
                    text = stringResource(R.string.deck_unsupported_protocol),
                    modifier = Modifier
                        .align(Alignment.Center)
                        .padding(48.dp),
                )
            }

            // El aviso baja desde arriba (con un pequeño rebote) al perder la conexión y
            // vuelve a subir al recuperarla.
            AnimatedVisibility(
                visible = !enabled,
                enter = slideInVertically(StDeskMotion.spatial()) { -it } + fadeIn(StDeskMotion.effects()),
                exit = slideOutVertically(StDeskMotion.spatial()) { -it } + fadeOut(StDeskMotion.fastEffects()),
                modifier = Modifier
                    .align(Alignment.TopCenter)
                    .padding(top = 8.dp),
            ) {
                ConnectionBanner(state.connection)
            }

            // Reproductor de la ventana flotante, a pantalla completa encima de la Home.
            val playerPip = pip
            AnimatedVisibility(
                visible = isPipPlayerOpen && playerPip != null && httpBaseUrl != null,
                enter = fadeIn(StDeskMotion.effects()),
                exit = fadeOut(StDeskMotion.fastEffects()),
            ) {
                if (playerPip != null && httpBaseUrl != null) {
                    PipPlayerScreen(
                        pip = playerPip,
                        session = sessions.firstOrNull { it.appKey == playerPip.sourceApp },
                        httpBaseUrl = httpBaseUrl,
                        videoStreamClient = videoStreamClient,
                        enabled = enabled,
                        onInvoke = { action -> invokeFor(playerPip.sourceApp, action) },
                        onClose = { isPipPlayerOpen = false },
                    )
                }
            }

            ErrorSnackbar(
                error = state.deck.lastError,
                onShown = onErrorShown,
                modifier = Modifier.align(Alignment.BottomCenter),
            )

            // El reloj va encima de todo; tocarlo vuelve a donde estabas.
            AnimatedVisibility(
                visible = isLocked,
                enter = fadeIn(tween(CLOCK_ENTER_MILLIS)),
                exit = fadeOut(StDeskMotion.fastEffects()),
            ) {
                ClockScreen(onDismiss = { isLocked = false })
            }
        }
    }
}

/**
 * Carrusel de tarjetas y dock.
 *
 * @param detailTransition transición del detalle: la tarjeta abierta se oculta aquí porque
 * en ese momento se dibuja ampliada encima.
 */
@Composable
private fun HomeContent(
    items: List<HomeItem>,
    detailTransition: Transition<String?>,
    enabled: Boolean,
    entranceMillis: () -> Float,
    onOpen: (appKey: String) -> Unit,
    onInvoke: (appKey: String, action: String) -> Unit,
    onInvokeDiscord: (action: String) -> Unit,
    onReorder: (List<String>) -> Unit,
    pipAppKey: String?,
    onOpenPip: () -> Unit,
    onLock: () -> Unit,
    onDisconnect: () -> Unit,
    modifier: Modifier = Modifier,
) {
    val scope = rememberCoroutineScope()
    val listState: LazyListState = rememberLazyListState()

    Column(modifier = modifier.padding(top = 26.dp)) {
        // Fundido entre el mensaje "No suena nada" y el carrusel.
        Crossfade(targetState = items.isEmpty(), animationSpec = StDeskMotion.effects(), label = "carrusel") { isEmpty ->
            if (isEmpty) {
                Box(
                    contentAlignment = Alignment.Center,
                    modifier = Modifier
                        .fillMaxWidth()
                        .height(MediaCardHeight),
                ) {
                    HomeMessage(stringResource(R.string.home_nothing_playing))
                }
            } else {
                // LazyRow: solo compone las tarjetas visibles (como un RecyclerView).
                LazyRow(
                    state = listState,
                    contentPadding = PaddingValues(horizontal = SIDE_PADDING),
                    horizontalArrangement = Arrangement.spacedBy(20.dp),
                ) {
                    itemsIndexed(items, key = { _, item -> item.appKey }) { index, item ->
                        // El hueco mantiene su tamaño aunque la tarjeta esté oculta (abierta en
                        // el detalle), para que las demás no se muevan.
                        Box(
                            modifier = Modifier
                                // animateItem: la tarjeta aparece, desaparece o cambia de sitio
                                // con una animación (al empezar o dejar de sonar una app, o al
                                // reordenar el dock).
                                .animateItem(
                                    fadeInSpec = StDeskMotion.effects(),
                                    placementSpec = StDeskMotion.spatial(),
                                    fadeOutSpec = StDeskMotion.fastEffects(),
                                )
                                .staggeredEntrance(index, entranceMillis)
                                .size(MediaCardWidth, MediaCardHeight),
                        ) {
                            detailTransition.AnimatedVisibility(
                                visible = { it != item.appKey },
                                enter = fadeIn(StDeskMotion.effects()),
                                exit = fadeOut(StDeskMotion.fastEffects()),
                            ) {
                                CompositionLocalProvider(LocalAnimatedVisibilityScope provides this) {
                                    when (item) {
                                        is HomeItem.Media -> MediaCard(
                                            session = item.session,
                                            enabled = enabled,
                                            onOpen = { onOpen(item.appKey) },
                                            onPrevious = { onInvoke(item.appKey, MediaActions.PREVIOUS) },
                                            onPlayPause = { onInvoke(item.appKey, MediaActions.PLAY_PAUSE) },
                                            onNext = { onInvoke(item.appKey, MediaActions.NEXT) },
                                            // Solo el navegador que tiene la ventana flotante abierta.
                                            onOpenPip = onOpenPip.takeIf { item.appKey == pipAppKey },
                                        )

                                        is HomeItem.Discord -> DiscordCard(
                                            voice = item.voice,
                                            enabled = enabled,
                                            onOpen = { onOpen(item.appKey) },
                                            onToggleMute = { onInvokeDiscord(DiscordActions.TOGGLE_MUTE) },
                                            onToggleDeaf = { onInvokeDiscord(DiscordActions.TOGGLE_DEAF) },
                                            onLeave = { onInvokeDiscord(DiscordActions.LEAVE_CHANNEL) },
                                            onRetry = { onInvokeDiscord(DiscordActions.RETRY) },
                                        )
                                    }
                                }
                            }
                        }
                    }
                }
            }
        }

        Spacer(Modifier.height(20.dp))

        Row(
            verticalAlignment = Alignment.CenterVertically,
            modifier = Modifier
                .padding(start = SIDE_PADDING, end = 26.dp)
                .height(DockHeight),
        ) {
            Dock(
                appKeys = items.map { it.appKey },
                appIconIds = items.associate { it.appKey to it.appIconId },
                // animateScrollToItem es suspend: se lanza en una corrutina de la pantalla.
                onSelect = { index -> scope.launch { listState.animateScrollToItem(index) } },
                onReorder = onReorder,
                firstEntranceIndex = DOCK_ENTRANCE_INDEX,
                entranceMillis = entranceMillis,
                modifier = Modifier
                    .weight(1f)
                    .staggeredEntrance(DOCK_ENTRANCE_INDEX - 1, entranceMillis),
            )
            Spacer(Modifier.width(17.dp))
            DockButton(
                icon = Icons.Filled.Lock,
                description = stringResource(R.string.home_lock),
                onClick = onLock,
                modifier = Modifier.staggeredEntrance(DOCK_ENTRANCE_INDEX + 1, entranceMillis),
            )
            Spacer(Modifier.width(12.dp))
            DockButton(
                icon = Icons.AutoMirrored.Filled.Logout,
                description = stringResource(R.string.deck_disconnect),
                onClick = onDisconnect,
                modifier = Modifier.staggeredEntrance(DOCK_ENTRANCE_INDEX + 2, entranceMillis),
                iconTint = StDeskColors.DisconnectIcon,
            )
        }
    }
}

/** Aviso flotante cuando no hay conexión ("Sin conexión · reintentando en 3 s"). */
@Composable
private fun ConnectionBanner(connection: ConnectionState, modifier: Modifier = Modifier) {
    // contentColor explícito: ClockBackground no está en el tema, así que Surface no
    // sabría qué color de texto usar encima y lo dejaría casi negro.
    Surface(
        shape = RoundedCornerShape(50),
        color = StDeskColors.ClockBackground,
        contentColor = StDeskColors.Text,
        modifier = modifier,
    ) {
        Column(
            horizontalAlignment = Alignment.CenterHorizontally,
            modifier = Modifier.padding(horizontal = 20.dp, vertical = 8.dp),
        ) {
            Text(text = connectionLabel(connection), style = MaterialTheme.typography.titleMedium)
            // Motivo del último fallo, para saber por qué no conecta sin mirar los logs.
            val reason = (connection as? ConnectionState.WaitingToRetry)?.reason
            if (reason != null) {
                Text(
                    text = reason,
                    style = MaterialTheme.typography.labelSmall,
                    color = StDeskColors.TextSecondary,
                    textAlign = TextAlign.Center,
                    maxLines = 2,
                )
            }
        }
    }
}

/** Muestra los errores del PC (p. ej. "No media session for 'spotify'.") como un aviso temporal. */
@Composable
private fun ErrorSnackbar(error: String?, onShown: () -> Unit, modifier: Modifier = Modifier) {
    val snackbarHostState = remember { SnackbarHostState() }
    LaunchedEffect(error) {
        if (error != null) {
            snackbarHostState.showSnackbar(error)
            onShown()
        }
    }
    SnackbarHost(snackbarHostState, modifier)
}

/**
 * Avisa de cualquier toque en la pantalla sin quitárselo a los botones.
 *
 * PointerEventPass.Initial: el evento se ve "de bajada", antes que los hijos, y no se
 * consume, así que los botones siguen recibiéndolo con normalidad.
 */
private fun Modifier.onAnyTouch(onTouch: () -> Unit): Modifier = pointerInput(Unit) {
    awaitPointerEventScope {
        while (true) {
            awaitPointerEvent(PointerEventPass.Initial)
            onTouch()
        }
    }
}

private val SIDE_PADDING = 33.dp

/** Posición del dock en la entrada escalonada: justo después de las primeras tarjetas. */
private const val DOCK_ENTRANCE_INDEX = 2
