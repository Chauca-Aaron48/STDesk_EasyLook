package io.github.chaucaaaron48.stdesk.data.pairing

import android.content.Context
import android.os.Build
import android.provider.Settings
import dagger.hilt.android.qualifiers.ApplicationContext
import javax.inject.Inject

/** Puerto: nombre del móvil que verá el PC en su consola ("Emparejado: POCO F5 Pro"). */
fun interface DeviceNameProvider {
    fun name(): String
}

/** Adaptador: el nombre que el usuario dio al móvil en Ajustes o, si no hay, el modelo. */
class AndroidDeviceNameProvider @Inject constructor(
    @ApplicationContext private val context: Context,
) : DeviceNameProvider {
    override fun name(): String =
        Settings.Global.getString(context.contentResolver, Settings.Global.DEVICE_NAME)
            ?.takeIf { it.isNotBlank() }
            ?: Build.MODEL
}
