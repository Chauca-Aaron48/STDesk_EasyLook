package io.github.chaucaaaron48.stdesk.data.settings

import android.content.Context
import androidx.core.content.edit
import dagger.hilt.android.qualifiers.ApplicationContext
import javax.inject.Inject
import javax.inject.Singleton

/** Puerto: guarda el orden de las apps del dock y del carrusel que eligió el usuario. */
interface AppOrderStore {
    /** Apps (appKey) en el orden elegido; lista vacía si nunca se ha reordenado. */
    fun load(): List<String>

    fun save(order: List<String>)
}

/** Adaptador: guarda el orden en SharedPreferences, en el mismo archivo que la dirección. */
@Singleton
class SharedPreferencesAppOrderStore @Inject constructor(
    @ApplicationContext context: Context,
) : AppOrderStore {

    private val preferences = context.getSharedPreferences(FILE_NAME, Context.MODE_PRIVATE)

    // Se guarda como texto separado por comas: los appKey no llevan comas ("spotify", "brave").
    override fun load(): List<String> =
        preferences.getString(KEY_ORDER, null).orEmpty().split(SEPARATOR).filter { it.isNotBlank() }

    override fun save(order: List<String>) {
        preferences.edit { putString(KEY_ORDER, order.joinToString(SEPARATOR)) }
    }

    private companion object {
        const val FILE_NAME = "stdesk_settings"
        const val KEY_ORDER = "appOrder"
        const val SEPARATOR = ","
    }
}
