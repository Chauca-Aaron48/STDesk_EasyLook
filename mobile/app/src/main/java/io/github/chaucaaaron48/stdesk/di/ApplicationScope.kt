package io.github.chaucaaaron48.stdesk.di

import javax.inject.Qualifier

/**
 * Marca el [kotlinx.coroutines.CoroutineScope] que vive mientras vive la app.
 *
 * Un "qualifier" distingue dos dependencias del mismo tipo: si algún día hay otro
 * CoroutineScope, Hilt sabrá cuál inyectar según esta etiqueta.
 */
@Qualifier
@Retention(AnnotationRetention.BINARY)
annotation class ApplicationScope
