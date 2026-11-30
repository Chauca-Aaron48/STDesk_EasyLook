package io.github.chaucaaaron48.stdesk.data.settings

import android.content.Context
import androidx.core.content.edit
import dagger.hilt.android.qualifiers.ApplicationContext
import javax.inject.Inject
import javax.inject.Singleton

/**
 * Puerto: guarda la última dirección del PC, para no tener que escribirla cada vez
 * y para reconectar sola al abrir la app.
 */
interface AddressStore {
    /** Última dirección guardada, o "" si nunca se ha conectado. */
    fun load(): String

    fun save(address: String)
}

/**
 * Adaptador: guarda la dirección en SharedPreferences, un pequeño archivo
 * clave-valor privado de la app (parecido a un .ini).
 */
@Singleton
class SharedPreferencesAddressStore @Inject constructor(
    @ApplicationContext context: Context,
) : AddressStore {

    private val preferences = context.getSharedPreferences(FILE_NAME, Context.MODE_PRIVATE)

    override fun load(): String = preferences.getString(KEY_ADDRESS, null).orEmpty()

    override fun save(address: String) {
        // edit { } abre una transacción y la aplica (en segundo plano) al terminar.
        preferences.edit { putString(KEY_ADDRESS, address) }
    }

    private companion object {
        const val FILE_NAME = "stdesk_settings"
        const val KEY_ADDRESS = "lastAddress"
    }
}
