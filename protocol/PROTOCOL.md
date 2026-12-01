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
- **Filtro de app** (`source`): texto que identifica una app. Se busca, sin distinguir mayúsculas, dentro del identificador que reporta Windows:
  - en `media.*`, dentro del `sourceApp` de la sesión multimedia. Por ejemplo, `"spotify"` encaja con `SpotifyAB.SpotifyMusic_zpdnekdrzrea0!Spotify` y `"brave"` con el navegador Brave;
  - en `audio.*`, dentro del `app` de la sesión de audio, que es el nombre del proceso, como en el mezclador de volumen de Windows (`Spotify`, `brave`).

  Así, el mismo filtro (`"spotify"`) sirve para los botones de música y para el volumen de esa app.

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

Ejemplo con argumentos: pasar a la siguiente canción **solo en Spotify**, aunque esté sonando otra app.

```json
{ "type": "invoke", "action": "media.next", "args": { "source": "spotify" } }
```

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
| `button` | `label`, `icon`, `action`, `args` (opcional) | Al pulsarlo envía `invoke` con `action` y, si los tiene, con `args` |
| `nowPlaying` | `state`, `source` (opcional) | Sin `source`: muestra título, artista y estado del topic `state`. Con `source`: muestra la sesión de esa app, tomada del topic `media.sessions` |
| `clock` | `format` | Reloj local del teléfono; no necesita al PC |
| `volume` | `source` | Volumen de una app (su barra del mezclador de Windows), tomado del topic `audio.sessions`. Deslizar envía `audio.setVolume`; el icono de altavoz envía `audio.toggleMute`, ambos con `source` |

Ejemplo de widget `volume` que ocupa dos celdas de alto:

```json
{ "id": "spotifyVolume", "type": "volume", "source": "spotify", "column": 4, "row": 0, "rowSpan": 2 }
```

Si la app recibe un widget de un tipo que no conoce, debe ignorarlo (no fallar), para mantener la compatibilidad hacia delante.

Lo mismo con los campos: una app que no conozca `source` o `args` los ignora. Por eso un layout con controles por app debe incluir también `state`: las apps antiguas mostrarán la sesión actual y sus botones controlarán esa sesión, en lugar de fallar.

```json
{ "id": "spotifyCard", "type": "nowPlaying", "state": "media.nowPlaying", "source": "spotify", "column": 0, "row": 0, "columnSpan": 4 },
{ "id": "spotifyNext", "type": "button", "label": "Next", "icon": "skip_next", "action": "media.next", "args": { "source": "spotify" }, "column": 2, "row": 1 }
```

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

`media.nowPlaying` es la sesión que Windows considera **actual** (normalmente la última que empezó a sonar). Para ver todas las apps a la vez existe `media.sessions`:

```json
{
  "type": "state",
  "topic": "media.sessions",
  "data": {
    "sessions": [
      {
        "sourceApp": "SpotifyAB.SpotifyMusic_zpdnekdrzrea0!Spotify",
        "title": "Ain't In LA",
        "artist": "Beachcrimes",
        "albumTitle": "Ain't In LA",
        "isPlaying": false,
        "isCurrent": false
      },
      {
        "sourceApp": "Brave",
        "title": "Cual Es La Peor Película Producida por Disney",
        "artist": "TopManias",
        "albumTitle": "",
        "isPlaying": true,
        "isCurrent": true
      }
    ]
  }
}
```

| Campo de cada sesión | Descripción |
|---|---|
| `sourceApp` | Identificador de la app que reproduce, tal como lo reporta Windows |
| `title`, `artist`, `albumTitle` | Lo que suena (pueden venir vacíos) |
| `isPlaying` | `true` si está reproduciendo; `false` si está en pausa o detenida |
| `isCurrent` | `true` en la sesión que también se publica en `media.nowPlaying` |

`sessions` es una lista vacía si no hay ninguna app reproduciendo. Va dentro de un objeto para poder añadir más campos en el futuro sin romper nada.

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

| Acción | Argumentos | Descripción |
|---|---|---|
| `media.playPause` | `source` (opcional) | Reproducir / pausar |
| `media.next` | `source` (opcional) | Siguiente pista |
| `media.previous` | `source` (opcional) | Pista anterior |
| `audio.volumeUp` | `source` (opcional) | Subir volumen |
| `audio.volumeDown` | `source` (opcional) | Bajar volumen |
| `audio.toggleMute` | `source` (opcional) | Silenciar / activar sonido |
| `audio.setVolume` | `source` (obligatorio), `level` (entero de 0 a 100) | Fijar el volumen exacto de una app |

Comportamiento de `source` en las acciones `media.*`:

- **Sin `source`**: actúa sobre la sesión actual. Si no hay ninguna, simula las teclas multimedia del teclado (comportamiento de siempre).
- **Con `source`**: actúa sobre la primera sesión cuyo `sourceApp` encaje con el filtro (si hay varias, se prefiere la actual). Si ninguna encaja, responde `result` con `ok: false` y un error como `No media session for 'spotify'.` En este caso **no** se simulan teclas, porque afectarían a otra app.

| Topic | Datos |
|---|---|
| `media.nowPlaying` | `hasSession`, `title`, `artist`, `albumTitle`, `isPlaying`, `sourceApp` |
| `media.sessions` | `sessions`: lista con `sourceApp`, `title`, `artist`, `albumTitle`, `isPlaying`, `isCurrent` |
| `audio.sessions` | `sessions`: lista con `app`, `level`, `isMuted` |

Comportamiento de `source` en las acciones `audio.*`:

- **Sin `source`**: actúa sobre el volumen general de Windows simulando las teclas de volumen (comportamiento de siempre; Windows muestra su indicador).
- **Con `source`**: actúa sobre la sesión de audio de esa app, la misma barra que se ve en el mezclador de volumen. `volumeUp` y `volumeDown` cambian el nivel en pasos de 5. Si la app no tiene sesión de audio, responde `result` con `ok: false` y un error como `No audio session for 'spotify'.`
- `audio.setVolume` exige `source` y `level`. Si falta alguno o `level` no es un entero entre 0 y 100, responde con un error.

`audio.sessions` tiene una entrada por app. Si una app tiene varias sesiones (por ejemplo, varias pestañas de Brave), aparecen agrupadas: `level` es el mayor de sus niveles, `isMuted` es `true` solo si todas están silenciadas, y las acciones se aplican a todas.

```json
{
  "type": "state",
  "topic": "audio.sessions",
  "data": {
    "sessions": [
      { "app": "brave", "level": 100, "isMuted": false },
      { "app": "Spotify", "level": 45, "isMuted": true }
    ]
  }
}
```

| Campo de cada sesión | Descripción |
|---|---|
| `app` | Nombre del proceso, como en el mezclador de volumen |
| `level` | Volumen de la app, de 0 a 100. Es relativo al volumen general, igual que en el mezclador |
| `isMuted` | `true` si la app está silenciada |

Los sonidos del sistema no se incluyen.

## Versionado

- **Cambios compatibles** (añadir acciones, topics, tipos de widget o campos opcionales): no cambian la versión.
- **Cambios incompatibles** (renombrar o eliminar campos, cambiar significados): incrementan `protocolVersion`.

### Historial

| Versión | Cambios |
|---|---|
| 1 | Versión inicial: `invoke`, `hello`, `layout`, `state`, `result`, `error`; widgets `button`, `nowPlaying` y `clock`. |
| 1 (compatible) | Control por app: topic `media.sessions`, argumento `source` en las acciones `media.*`, campo `args` en `button` y campo `source` en `nowPlaying`. |
| 1 (compatible) | Volumen por app: topic `audio.sessions`, argumento `source` en las acciones `audio.*`, acción `audio.setVolume` y widget `volume`. |
