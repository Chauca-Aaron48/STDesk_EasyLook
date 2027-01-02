# Protocolo STDesk — v1

Contrato de comunicación entre el servidor del PC (`server/`) y la app móvil (`mobile/`).
Cualquier cambio en los mensajes se documenta aquí **antes** de implementarlo en ambos lados.

## Conexión

| | |
|---|---|
| Transporte | WebSocket cifrado (TLS), mensajes de texto UTF-8 con JSON |
| URL | `wss://<IP_DEL_PC>:8765/ws` |
| Autenticación | Cabecera `Authorization: Bearer <token>` en todas las peticiones (ver [Emparejamiento](#emparejamiento)) |
| Por USB | `adb reverse tcp:8765 tcp:8765` → `wss://localhost:8765/ws` (escribiendo `localhost` como IP del PC, ya emparejado) |
| Tamaño máximo | 64 KB por mensaje entrante (si se supera, el servidor cierra con código 1009) |
| Keep-alive | El servidor envía un ping WebSocket cada 15 s |

Todos los mensajes son objetos JSON con un campo `type` que indica su tipo. Los nombres de los campos van en **camelCase**. Los campos `null` se omiten.

## Emparejamiento

El servidor solo atiende a móviles emparejados. Todo va cifrado con un certificado propio del PC, que no firma ninguna autoridad: el móvil lo reconoce por su **huella**, que recibe en el QR.

### Certificado

- El PC lo crea la primera vez (ECDSA P-256, válido 10 años) y lo guarda cifrado con DPAPI en `%LOCALAPPDATA%\STDesk\certificate.bin`. No cambia entre arranques.
- **Huella**: SHA-256 del certificado completo en DER, en Base64 URL sin relleno (43 caracteres).
- El móvil solo acepta el certificado con esa huella y no comprueba el nombre ni la IP del servidor, porque la IP del PC puede cambiar.

### QR

Si no hay ningún móvil emparejado (o el servidor arrancó con `--emparejar`), el PC abre una ventana con un QR de este enlace y el enlace en texto para copiarlo (si no puede abrirla, los muestra en la consola):

```
stdesk://pair?v=1&h=192.168.1.20,10.0.0.5&p=8765&c=<código>&fp=<huella>
```

| Parámetro | Significado |
|---|---|
| `v` | Versión del formato del enlace: `1` |
| `h` | IPs del PC en la red local, separadas por comas; el móvil las prueba en orden |
| `p` | Puerto del servidor |
| `c` | Código de un solo uso: 16 bytes aleatorios en Base64 URL. Caduca a los 5 minutos y deja de valer en cuanto se usa. Al caducar, la consola muestra otro QR |
| `fp` | Huella del certificado |

### `POST /pair`

El móvil cambia el código por un token propio. Es la única ruta, aparte del diagnóstico `GET /`, que no pide token.

```json
{ "code": "9YRpCmwoBllxnTVbcFSgfA", "deviceName": "POCO F5 Pro" }
```

| Respuesta | Cuándo |
|---|---|
| `200` `{ "deviceId": "…", "token": "…" }` | Código correcto. El token (32 bytes aleatorios en Base64 URL) es el que el móvil envía desde entonces en `Authorization: Bearer <token>` |
| `400` `{ "error": "…" }` | Falta el código |
| `403` `{ "error": "…" }` | Código incorrecto, caducado o ya usado, o el PC no está en modo de emparejamiento |

`deviceName` es opcional: el PC lo muestra en la consola y en sus logs. Se quitan los caracteres de control y se recorta a 64 caracteres.

### Token

- El PC guarda solo el hash SHA-256 de cada token, en `%LOCALAPPDATA%\STDesk\devices.bin` (cifrado con DPAPI).
- `/ws`, `/video/{id}` y `/assets/{id}` responden `401` si falta la cabecera o el token no es de ningún móvil emparejado. La conexión no llega a abrirse.
- Arrancar el servidor con `--olvidar-dispositivos` borra todos los emparejamientos: los móviles recibirán `401` y tendrán que escanear un QR nuevo.
- `--olvidar-dispositivo <nombre o id>` borra solo ese móvil. Al revocar un móvil, el PC también corta sus conexiones abiertas (`/ws`, vídeo, descargas): la app reintenta, recibe `401` y pide escanear el QR. Los demás móviles no notan nada.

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
        "isCurrent": false,
        "artworkId": "3f9a1c0be27d4e81"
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
| `artworkId` | Opcional. Id de la carátula (portada del álbum o miniatura del vídeo); no viene si la app no da ninguna |
| `appIconId` | Opcional. Id del icono de la aplicación instalada en Windows, disponible en `GET /assets/{id}` |

`sessions` es una lista vacía si no hay ninguna app reproduciendo. Va dentro de un objeto para poder añadir más campos en el futuro sin romper nada.

### Carátulas: `GET /assets/{id}`

Las imágenes no viajan por el WebSocket: se reenviarían enteras con cada cambio de estado (por ejemplo, al pausar). El estado solo lleva su id, y el teléfono descarga la imagen por HTTPS del mismo puerto, con el mismo token:

```
GET https://192.168.1.20:8765/assets/3f9a1c0be27d4e81
Authorization: Bearer <token>
```

La respuesta trae la imagen con su `Content-Type` (normalmente `image/png` o `image/jpeg`), o `404` si ya no existe. El id se calcula a partir del contenido: la misma imagen siempre tiene la misma URL, así que el teléfono puede guardarla en caché sin límite de tiempo. El servidor solo conserva las últimas 64 imágenes.

### Vídeo en directo: `/video/{id}`

Algunas integraciones emiten vídeo, por ejemplo la ventana flotante (imagen en imagen) del navegador. El vídeo va por un WebSocket aparte del principal, en el mismo puerto, para no retrasar los mensajes de estado:

```
wss://192.168.1.20:8765/video/pip
```

Como el resto, necesita la cabecera `Authorization: Bearer <token>`.

- Cada mensaje binario que envía el PC es un fotograma completo en JPEG. Si el teléfono va lento, el PC descarta los fotogramas intermedios y envía el más reciente.
- El teléfono no envía nada por este WebSocket, solo lo cierra al dejar de ver el vídeo.
- Cuando la fuente termina (por ejemplo, se cierra la ventana), el PC cierra el WebSocket con un cierre normal (`1000`). Si no hay nada que emitir, lo cierra enseguida.
- Un `id` desconocido responde `404`.

| `id` | Fuente |
|---|---|
| `pip` | La ventana flotante de imagen en imagen del navegador (topic `pip.window`). Mientras algún teléfono la ve, sale de la pantalla del PC; vuelve a su sitio cuando el último cierra el vídeo |

El contenido protegido (Netflix, Disney+...) sale en negro: Windows no permite capturarlo.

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
| `discord.toggleMute` | — | Silenciar / activar tu micrófono en Discord |
| `discord.toggleDeaf` | — | Ensordecerte / dejar de ensordecerte en Discord |
| `discord.setUserVolume` | `userId` (obligatorio), `volume` (entero de 0 a 200) | Volumen con el que oyes a una persona de la llamada (100 = normal) |
| `discord.setInputVolume` | `volume` (entero de 0 a 100) | Volumen de tu micrófono en Discord |
| `discord.leaveChannel` | — | Salir del canal de voz (si compartías pantalla, también se corta) |
| `discord.retry` | — | Volver a pedir la autorización en Discord tras rechazarla |

Comportamiento de `source` en las acciones `media.*`:

- **Sin `source`**: actúa sobre la sesión actual. Si no hay ninguna, simula las teclas multimedia del teclado (comportamiento de siempre).
- **Con `source`**: actúa sobre la primera sesión cuyo `sourceApp` encaje con el filtro (si hay varias, se prefiere la actual). Si ninguna encaja, responde `result` con `ok: false` y un error como `No media session for 'spotify'.` En este caso **no** se simulan teclas, porque afectarían a otra app.

| Topic | Datos |
|---|---|
| `media.nowPlaying` | `hasSession`, `title`, `artist`, `albumTitle`, `isPlaying`, `sourceApp` |
| `media.sessions` | `sessions`: lista con `sourceApp`, `title`, `artist`, `albumTitle`, `isPlaying`, `isCurrent` y, si hay carátula, `artworkId` |
| `audio.sessions` | `sessions`: lista con `app`, `level`, `isMuted` |
| `pip.window` | `isOpen`, `sourceApp`, `title`, `width`, `height` |
| `discord.voice` | `status`, `isMuted`, `isDeafened`, `channel`, `members`, `appIconId`, `inputVolume`, `connectionState`, `ping` |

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

`pip.window` indica si hay una ventana flotante de imagen en imagen abierta en un navegador (Chrome, Edge, Brave, Opera, Vivaldi o Firefox). Su vídeo está en `/video/pip`. No tiene acciones propias: para pausar o cambiar de vídeo se usan las acciones `media.*` con `source` igual a `sourceApp`.

```json
{
  "type": "state",
  "topic": "pip.window",
  "data": { "isOpen": true, "sourceApp": "brave", "title": "Imagen en imagen", "width": 480, "height": 270 }
}
```

| Campo | Descripción |
|---|---|
| `isOpen` | `true` si hay una ventana flotante abierta. Si es `false`, el resto de campos viene vacío o a 0 |
| `sourceApp` | Proceso del navegador en minúsculas (`brave`, `chrome`, `msedge`...) |
| `title` | Título de la ventana |
| `width`, `height` | Tamaño de la ventana en píxeles |

`discord.voice` es la llamada de Discord en el PC: tu micrófono y auriculares, el canal de voz y quién está dentro. El volumen de la app Discord entera no va aquí: es su sesión en `audio.sessions`.

| Campo | Descripción |
|---|---|
| `status` | `notConfigured` (faltan `Discord:ClientId` y `Discord:ClientSecret` en el PC), `discordClosed`, `waitingAuthorization` (Discord muestra en el PC la ventana para autorizar a STDesk), `authorizationFailed` (se rechazó; `discord.retry` pregunta de nuevo) o `connected`. Solo con `connected` vienen los demás datos |
| `isMuted`, `isDeafened` | Tu micrófono y tus auriculares |
| `channel` | `{ id, name }` del canal de voz; no viene si no estás en ninguno |
| `members` | Personas del canal (tú primero, el resto por nombre): `id`, `name`, `volume` (0-200), `isSpeaking`, `isMuted`, `isDeafened`, `isSelf` y, opcional, `avatarId` (foto de perfil en `GET /assets/{id}`; falta si no tiene o aún no se descargó, y entonces se muestra la inicial) |
| `appIconId` | Opcional. Icono de Discord en `GET /assets/{id}` |
| `inputVolume` | Opcional. Volumen de tu micrófono, de 0 a 100 |
| `connectionState` | Opcional; solo dentro de un canal. `connected`, `connecting`, `noRoute` (Discord no llega al servidor de voz) o `disconnected` |
| `ping` | Opcional. Último ping al servidor de voz en ms; solo con `connectionState: connected` |

## Versionado

- **Cambios compatibles** (añadir acciones, topics, tipos de mensaje o campos opcionales): no cambian la versión.
- **Cambios incompatibles** (renombrar o eliminar campos, cambiar significados): incrementan `protocolVersion`.

La app debe ignorar los mensajes de un `type` que no conoce y los campos que no conoce, en lugar de fallar.

### Historial

| Versión | Cambios |
|---|---|
| 1 | Versión inicial: `invoke`, `hello`, `layout`, `state`, `result`, `error`; widgets `button`, `nowPlaying` y `clock`. |
| 1 (compatible) | Control por app: topic `media.sessions`, argumento `source` en las acciones `media.*`, campo `args` en `button` y campo `source` en `nowPlaying`. |
| 1 (compatible) | Volumen por app: topic `audio.sessions`, argumento `source` en las acciones `audio.*`, acción `audio.setVolume` y widget `volume`. |
| 1 | Se elimina el mensaje `layout` y sus widgets. La app compone su interfaz a partir de los topics de estado. Las apps anteriores a este cambio ya no reciben su cuadrícula. |
| 1 (compatible) | Carátulas: campo `artworkId` en `media.sessions` y ruta HTTP `GET /assets/{id}`. |
| 1 (compatible) | Imagen en imagen: topic `pip.window` y vídeo en directo por `/video/{id}`. |
| 1 (compatible) | Discord: topic `discord.voice` y acciones `discord.toggleMute`, `discord.toggleDeaf`, `discord.setUserVolume`, `discord.setInputVolume`, `discord.leaveChannel` y `discord.retry`. |
| 1 (transporte) | Emparejamiento: conexión cifrada (`wss://`, `https://`) con certificado propio, `POST /pair` y token obligatorio en `/ws`, `/video/{id}` y `/assets/{id}`. Los mensajes no cambian, pero las apps anteriores ya no pueden conectarse: no usan TLS ni envían token. |
