package io.github.chaucaaaron48.stdesk.di

import dagger.Binds
import dagger.Module
import dagger.Provides
import dagger.hilt.InstallIn
import dagger.hilt.components.SingletonComponent
import io.github.chaucaaaron48.stdesk.data.connection.DeckConnection
import io.github.chaucaaaron48.stdesk.data.connection.OkHttpDeckConnection
import io.github.chaucaaaron48.stdesk.data.connection.ReconnectPolicy
import io.github.chaucaaaron48.stdesk.data.pairing.AuthInterceptor
import io.github.chaucaaaron48.stdesk.data.pairing.OkHttpPairingClient
import io.github.chaucaaaron48.stdesk.data.pairing.PairingClient
import io.github.chaucaaaron48.stdesk.data.pairing.PairingStore
import io.github.chaucaaaron48.stdesk.data.pairing.PinnedTrustManager
import java.util.concurrent.TimeUnit
import javax.inject.Singleton
import kotlinx.coroutines.CoroutineScope
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.SupervisorJob
import okhttp3.OkHttpClient

/**
 * Registro de dependencias de red (equivalente a un método `AddXxx()` del servidor).
 *
 * @InstallIn(SingletonComponent): lo registrado aquí vive mientras vive la app.
 */
@Module
@InstallIn(SingletonComponent::class)
abstract class ConnectionModule {

    /**
     * Cuando alguien pida un [DeckConnection], Hilt entrega un [OkHttpDeckConnection].
     * Es la línea que conecta el puerto con su adaptador
     * (como `services.AddSingleton<IMediaController, WindowsMediaController>()`).
     */
    @Binds
    abstract fun bindDeckConnection(implementation: OkHttpDeckConnection): DeckConnection

    @Binds
    abstract fun bindPairingClient(implementation: OkHttpPairingClient): PairingClient

    // `companion object` dentro de un módulo: sitio para los @Provides, que crean
    // objetos que no son nuestros (OkHttpClient) o necesitan configuración.
    companion object {

        @Provides
        @Singleton
        fun provideOkHttpClient(pairingStore: PairingStore): OkHttpClient {
            val builder = OkHttpClient.Builder()
                // Red local: si en 5 s no responde, el PC no está disponible.
                .connectTimeout(5, TimeUnit.SECONDS)
                // Ping periódico: detecta una conexión muerta (p. ej. el teléfono
                // perdió el Wi-Fi) en lugar de quedarse esperando para siempre.
                .pingInterval(10, TimeUnit.SECONDS)
                // El token del emparejamiento en cada petición al PC (WebSocket, carátulas, vídeo).
                .addInterceptor(AuthInterceptor(pairingStore))

            // Solo se acepta el certificado del PC emparejado (ver PinnedTrustManager).
            return PinnedTrustManager.pin(builder) { pairingStore.load()?.fingerprint }.build()
        }

        @Provides
        fun provideReconnectPolicy(): ReconnectPolicy = ReconnectPolicy()

        /**
         * SupervisorJob: si una tarea del scope falla, las demás siguen vivas
         * (mismo objetivo que el aislamiento de plugins del IntegrationHost).
         */
        @Provides
        @Singleton
        @ApplicationScope
        fun provideApplicationScope(): CoroutineScope =
            CoroutineScope(SupervisorJob() + Dispatchers.Default)
    }
}
