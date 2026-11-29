package io.github.chaucaaaron48.stdesk

import android.app.Application
import dagger.hilt.android.HiltAndroidApp

/**
 * Punto de entrada de la app: Android la crea antes que cualquier pantalla.
 *
 * @HiltAndroidApp hace que Hilt genere aquí el contenedor de dependencias de toda
 * la app. Es el equivalente al `builder.Services...` + `builder.Build()` del
 * Program.cs del servidor: el "composition root".
 */
@HiltAndroidApp
class StDeskApplication : Application()
