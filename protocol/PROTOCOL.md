# Protocolo STDesk — v1

Contrato de comunicación entre el servidor del PC (`server/`) y la app móvil (`mobile/`).
Cualquier cambio en los mensajes se documenta aquí **antes** de implementarlo en ambos lados.

## Conexión

| | |
|---|---|
| Transporte | WebSocket, mensajes de texto UTF-8 con JSON |
| URL | `ws://<IP_DEL_PC>:8765/ws` |
| Por USB | `adb reverse tcp:8765 tcp:8765` → `ws://localhost:8765/ws` |
| Tamaño máximo | 64 KB por mensaje entrante (si se supera, el servidor cierra con código 1009) |
| Keep-alive | El servidor envía un ping WebSocket cada 15 s |

Todos los mensajes son objetos JSON con un campo `type` que indica su tipo. Los nombres de los campos van en **camelCase**. Los campos `null` se omiten.

## Identificadores

- **Integración**: `media`, `audio`...
- **Acción**: `<integración>.<acción>`, p. ej. `media.next`
- **Topic de estado**: `<integración>.<dato>`, p. ej. `media.nowPlaying`

## Secuencia al conectar

```
Teléfono                         PC
   │ ──── conexión WebSocket ───▶ │
   │ ◀─────────── hello ───────── │  versión + catálogo de integraciones y acciones
   │ ◀─────────── layout ──────── │  qué widgets dibujar
   │ ◀─────────── state × N ───── │  último valor conocido de cada topic
   │                              │
   │ ──────────── invoke ───────▶ │  el usuario pulsa un botón
   │ ◀─────────── result ──────── │
   │ ◀─────────── state ───────── │  cada vez que algo cambia en el PC
```

## Teléfono → PC

### `invoke`: ejecutar una acción

```json
{ "type": "invoke", "action": "media.next", "requestId": "42" }
```

| Campo | Tipo | Obligatorio | Descripción |
|---|---|---|---|
| `action` | string | sí | Id completo de la acción |
| `args` | object | no | Argumentos de la acción |
| `requestId` | string | no | Si viene, el `result` lo repite |

## PC → Teléfono

### `hello`

```json
{
  "type": "hello",
  "protocolVersion": 1,
  "serverName": "STDesk",
  "integrations": [
    {
      "id": "media",
      "displayName": "Media",
      "actions": [ { "id": "media.next", "description": "Next track" } ]
    }
  ]
}
```

La app debe comprobar `protocolVersion` y avisar si no la soporta.

### `layout` (server-driven UI)

```json
{
  "type": "layout",
  "layout": {
    "version": 1,
    "columns": 4,
    "rows": 3,
    "widgets": [
      { "id": "next", "type": "button", "label": "Next", "icon": "skip_next", "action": "media.next", "column": 2, "row": 1 }
    ]
  }
}
```

Campos comunes de un widget: `id`, `type`, `column`, `row`, `columnSpan` (por defecto 1) y `rowSpan` (por defecto 1).

| `type` | Campos propios | Comportamiento |
|---|---|---|
| `button` | `label`, `icon`, `action` | Al pulsarlo envía `invoke` con `action` |
| `nowPlaying` | `state` | Muestra título, artista y estado del topic indicado |
| `clock` | `format` | Reloj local del teléfono; no necesita al PC |

Si la app recibe un widget de un tipo que no conoce, debe ignorarlo (no fallar), para mantener la compatibilidad hacia delante.

### `state`

```json
{
  "type": "state",
  "topic": "media.nowPlaying",
  "data": {
    "hasSession": true,
    "title": "Ain't In LA",
    "artist": "Beachcrimes",
    "albumTitle": "Ain't In LA",
    "isPlaying": true,
    "sourceApp": "SpotifyAB.SpotifyMusic_zpdnekdrzrea0!Spotify"
  }
}
```

Solo se envía cuando el valor cambia.

### `result`

```json
{ "type": "result", "requestId": "42", "ok": false, "error": "Unknown action 'media.foo'." }
```

### `error`

Mensaje que no corresponde a ninguna petición concreta (JSON mal formado, `type` desconocido...).

```json
{ "type": "error", "message": "Invalid message: ..." }
```

## Catálogo actual

| Acción | Descripción |
|---|---|
| `media.playPause` | Reproducir / pausar |
| `media.next` | Siguiente pista |
| `media.previous` | Pista anterior |
| `audio.volumeUp` | Subir volumen |
| `audio.volumeDown` | Bajar volumen |
| `audio.toggleMute` | Silenciar / activar sonido |

| Topic | Datos |
|---|---|
| `media.nowPlaying` | `hasSession`, `title`, `artist`, `albumTitle`, `isPlaying`, `sourceApp` |

## Versionado

- **Cambios compatibles** (añadir acciones, topics, tipos de widget o campos opcionales): no cambian la versión.
- **Cambios incompatibles** (renombrar o eliminar campos, cambiar significados): incrementan `protocolVersion`.
