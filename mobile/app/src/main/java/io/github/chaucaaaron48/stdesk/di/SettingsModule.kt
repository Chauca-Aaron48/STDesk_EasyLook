package io.github.chaucaaaron48.stdesk.di

import dagger.Binds
import dagger.Module
import dagger.hilt.InstallIn
import dagger.hilt.components.SingletonComponent
import io.github.chaucaaaron48.stdesk.data.settings.AddressStore
import io.github.chaucaaaron48.stdesk.data.settings.AppOrderStore
import io.github.chaucaaaron48.stdesk.data.settings.SharedPreferencesAppOrderStore
import io.github.chaucaaaron48.stdesk.data.settings.SharedPreferencesAddressStore

/** Registro de las preferencias guardadas en el teléfono. */
@Module
@InstallIn(SingletonComponent::class)
abstract class SettingsModule {

    @Binds
    abstract fun bindAddressStore(implementation: SharedPreferencesAddressStore): AddressStore

    @Binds
    abstract fun bindAppOrderStore(implementation: SharedPreferencesAppOrderStore): AppOrderStore
}
