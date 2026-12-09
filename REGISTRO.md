# Registro de cambios

- 2026-11-27 Base del proyecto: servidor .NET con plugins y prueba con Spotify.
- 2026-11-28 Arquitectura corregida, CI del servidor y proyecto base de Android (Hilt, OkHttp, JSON).
- 2026-11-28 Android: mensajes del protocolo en Kotlin con tests y WebSocket con reconexión automática.
- 2026-11-30 Android: pantallas de conexión, deck y permiso de red local, más CI de la app.
- 2026-11-30 Control de media por app (`media.sessions`, `source`) y volumen por app con el mezclador de Windows (`audio.sessions`).
- 2026-12-02 `disenioApp` (sin commit): se elimina el `layout` del servidor y la app compone la UI en Compose.
- 2026-12-02 `disenioApp`: nueva Home con carrusel, dock, detalle por app, modo reloj tras 45 s, nuevo tema y orden de apps guardado.
- 2026-12-02 `disenioApp`: carátulas e iconos de apps de Windows servidos por `GET /assets/{id}` (`artworkId`, `appIconId`).
- 2026-12-02 `disenioApp`: README, PROTOCOL.md y ARQUITECTURA.md actualizados. Falta `appIconId` en la tabla de topics y el historial.
- 2026-12-09 `disenioApp`: iconos en círculo (`AppLogo`): sin margen transparente; los que traen fondo propio (Store) lo llenan, el resto al 65 % sobre gris.
