package io.github.chaucaaaron48.stdesk.di

import dagger.Binds
import dagger.Module
import dagger.hilt.InstallIn
import dagger.hilt.components.SingletonComponent
import io.github.chaucaaaron48.stdesk.data.pairing.AndroidDeviceNameProvider
import io.github.chaucaaaron48.stdesk.data.pairing.DeviceNameProvider
import io.github.chaucaaaron48.stdesk.data.pairing.KeystorePairingStore
import io.github.chaucaaaron48.stdesk.data.pairing.PairingStore
import io.github.chaucaaaron48.stdesk.data.settings.AppOrderStore
import io.github.chaucaaaron48.stdesk.data.settings.SharedPreferencesAppOrderStore

/** Registro de las preferencias guardadas en el teléfono. */
@Module
@InstallIn(SingletonComponent::class)
abstract class SettingsModule {

    @Binds
    abstract fun bindPairingStore(implementation: KeystorePairingStore): PairingStore

    @Binds
    abstract fun bindDeviceNameProvider(implementation: AndroidDeviceNameProvider): DeviceNameProvider

    @Binds
    abstract fun bindAppOrderStore(implementation: SharedPreferencesAppOrderStore): AppOrderStore
}
