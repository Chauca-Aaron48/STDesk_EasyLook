// Archivo de build raíz: declara los plugins que usan los módulos, sin aplicarlos
// aquí ("apply false"). Así todos los módulos comparten la misma versión.
plugins {
    alias(libs.plugins.android.application) apply false
    alias(libs.plugins.kotlin.compose) apply false
    alias(libs.plugins.kotlin.serialization) apply false
    alias(libs.plugins.ksp) apply false
    alias(libs.plugins.hilt.android) apply false
}
