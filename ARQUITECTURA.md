# Arquitectura de STDesk

STDesk convierte un teléfono Android en un panel de control para un PC con Windows, al estilo Stream Deck. Hoy se centra en controlar la reproducción y el audio desde el teléfono. El servidor detecta las sesiones disponibles en Windows y la app muestra controles para cada aplicación.

## Vista general

```mermaid
flowchart LR
    Android["Android · Compose, ViewModel y repositorio"]
    Server["Windows · STDesk.Server"]
    Media["Plugin Media"]
    Audio["Plugin Audio"]
    Windows["APIs y entrada de Windows"]

    Android <-->|WebSocket cifrado · JSON v1| Server
    Server <--> Media
    Server <--> Audio
    Media <--> Windows
    Audio <--> Windows
```

El repositorio contiene [el servidor .NET](server/STDesk.slnx), [la app Android](mobile/app) y [la especificación del protocolo](protocol/PROTOCOL.md). El PC ejecuta las acciones y publica el estado. El teléfono presenta ese estado y envía las órdenes del usuario.

## Servidor Windows

El servidor usa **C#, ASP.NET Core y .NET 10**, con una arquitectura de **microkernel con plugins**. Las integraciones se registran mediante inyección de dependencias al arrancar y se ejecutan dentro del proceso del servidor.

| Proyecto | Responsabilidad |
|---|---|
| [STDesk.Core](server/src/STDesk.Core) | Define los contratos `IIntegration`, `IntegrationAction` e `IStatePublisher`. |
| [STDesk.Server](server/src/STDesk.Server) | Abre el WebSocket, dirige cada acción al plugin correspondiente y distribuye el estado a los clientes. También empareja los teléfonos y exige su token en cada petición. |
| [STDesk.Integrations.Media](server/src/STDesk.Integrations.Media) | Lee las sesiones multimedia de Windows, publica los datos de reproducción y controla la pista anterior, la siguiente y la reproducción o pausa. |
| [STDesk.Integrations.Audio](server/src/STDesk.Integrations.Audio) | Usa Core Audio para leer y controlar el volumen y el silencio por aplicación. Para el volumen general simula las teclas de Windows. |
| [STDesk.Integrations.PictureInPicture](server/src/STDesk.Integrations.PictureInPicture) | Detecta la ventana flotante (imagen en imagen) del navegador y la retransmite al teléfono como JPEG con Windows.Graphics.Capture. |
| [STDesk.Integrations.Discord](server/src/STDesk.Integrations.Discord) | Habla con la app de escritorio de Discord por su RPC local (tubería `discord-ipc-N`): silenciar, ensordecer, quién está en la llamada y quién habla, y volumen por persona. |
| [STDesk.Platform.Windows](server/src/STDesk.Platform.Windows) | Proporciona el adaptador Win32 compartido que simula pulsaciones mediante `SendInput`. |

Los plugins usan **puertos y adaptadores**. La lógica de Media depende de `IMediaController` y la de Audio depende de `IVolumeController` e `IAudioSessionController`. Esto permite probar las integraciones con implementaciones simuladas y cambiar el acceso a Windows sin modificar su lógica. [Puertos de Media](server/src/STDesk.Integrations.Media/Ports) · [Puertos de Audio](server/src/STDesk.Integrations.Audio/Ports)

El servidor conserva el último estado por tema y lo envía al conectar un cliente. Durante la sesión difunde los cambios y usa una cola acotada por cliente para serializar los envíos. El trabajo en segundo plano de cada integración se supervisa por separado y se reintenta si falla. [StateHub](server/src/STDesk.Server/State/StateHub.cs) · [ClientConnection](server/src/STDesk.Server/Connections/ClientConnection.cs) · [IntegrationHost](server/src/STDesk.Server/Integrations/IntegrationHost.cs)

### Seguridad

Todo lo relacionado con el emparejamiento está en [`STDesk.Server/Security`](server/src/STDesk.Server/Security):

- [`CertificateStore`](server/src/STDesk.Server/Security/CertificateStore.cs) crea una sola vez el certificado propio del PC y lo guarda con DPAPI. Kestrel lo usa para servir `wss://` y `https://`.
- [`PairingService`](server/src/STDesk.Server/Security/PairingService.cs) abre la ventana de emparejamiento cuando no hay teléfonos emparejados o se arranca con `--emparejar`. La ventana ([`PairingWindow`](server/src/STDesk.Server/Ui/PairingWindow.cs)) es Windows Forms con WebView2 y su diseño es una página HTML/CSS/JS en [`Ui/Pairing`](server/src/STDesk.Server/Ui/Pairing); C# solo le envía el QR, el enlace, la caducidad y el aviso de emparejado. Si WebView2 no está disponible, el QR sale en la consola. [`PairingSession`](server/src/STDesk.Server/Security/PairingSession.cs) guarda el código de un solo uso y [`PairingEndpoint`](server/src/STDesk.Server/Security/PairingEndpoint.cs) lo cambia por un token en `POST /pair`.
- [`PairedDeviceStore`](server/src/STDesk.Server/Security/PairedDeviceStore.cs) guarda el hash del token de cada teléfono, también con DPAPI.
- [`DeviceAuthenticationMiddleware`](server/src/STDesk.Server/Security/DeviceAuthenticationMiddleware.cs) va delante de todos los endpoints y responde `401` sin un token válido. Una integración nueva queda protegida sin hacer nada. También apunta cada petición abierta en [`DeviceConnections`](server/src/STDesk.Server/Security/DeviceConnections.cs).
- [`DeviceRevoker`](server/src/STDesk.Server/Security/DeviceRevoker.cs) quita el acceso a un teléfono: borra su token y corta sus conexiones abiertas sin tocar las de los demás. Lo usa `--olvidar-dispositivo` y lo usará el panel.

### Segundo plano

El servidor no necesita consola. Las piezas están en [`Hosting`](server/src/STDesk.Server/Hosting) y [`Ui`](server/src/STDesk.Server/Ui):

- [`SingleInstance`](server/src/STDesk.Server/Hosting/SingleInstance.cs) es un mutex con nombre: solo un proceso puede tenerlo. Si ya lo tiene otro, [`RunningInstance`](server/src/STDesk.Server/Hosting/RunningInstance.cs) le envía los argumentos por [`InstanceChannel`](server/src/STDesk.Server/Hosting/InstanceChannel.cs), un *named pipe* limitado al usuario de Windows (`PipeOptions.CurrentUserOnly`), y termina con el código que le devuelve. En el servidor activo, [`InstanceServer`](server/src/STDesk.Server/Hosting/InstanceServer.cs) recibe la orden e [`InstanceCommandHandler`](server/src/STDesk.Server/Hosting/InstanceCommandHandler.cs) la ejecuta. Así `--olvidar-dispositivo` actúa sobre la lista que usa el servidor (memoria y archivo) y corta las conexiones; sin esto, otra copia cambiaría el archivo, el servidor seguiría aceptando al móvil y al guardar lo volvería a añadir.
- [`TrayIcon`](server/src/STDesk.Server/Ui/TrayIcon.cs) es el icono junto al reloj, en su propio hilo STA como la ventana del QR. Pide emparejar a través de `IPairingTrigger` (lo implementa `PairingService`, que ya no solo empareja al arrancar) y muestra avisos con `IUserNotifier`.
- [`StartupRegistration`](server/src/STDesk.Server/Hosting/StartupRegistration.cs) activa "Iniciar con Windows" en la clave `Run` del usuario, detrás de la interfaz `IRunKey` para probarlo sin el registro.
- [`FileLoggerProvider`](server/src/STDesk.Server/Logging/FileLoggerProvider.cs) escribe un log por día y borra los de más de 7 días. La consola solo se usa si existe: en Release el ejecutable es una aplicación de Windows (`WinExe`) y [`ConsoleAttachment`](server/src/STDesk.Server/Hosting/ConsoleAttachment.cs) se engancha a la terminal que lo lanzó para que los comandos muestren su salida.
- La configuración se lee de la carpeta del programa (`ContentRootPath`), no de la carpeta actual, que al iniciar sesión es otra.

## App Android

La app usa **Kotlin, Jetpack Compose y MVVM con repositorio**. Hilt configura la inyección de dependencias.

- [`OkHttpDeckConnection`](mobile/app/src/main/java/io/github/chaucaaaron48/stdesk/data/connection/OkHttpDeckConnection.kt) mantiene el WebSocket y gestiona los reintentos. Deja de reintentar si el PC ya no reconoce el teléfono (`401`) o si el certificado no coincide.
- [`data/pairing`](mobile/app/src/main/java/io/github/chaucaaaron48/stdesk/data/pairing) empareja con el PC: lee el enlace del QR, lo cambia por un token, guarda ese token cifrado con el Android Keystore, solo acepta el certificado con la huella emparejada (`PinnedTrustManager`) y añade el token a cada petición (`AuthInterceptor`). El WebSocket, las carátulas y el vídeo comparten el mismo `OkHttpClient`, así que todo queda protegido a la vez.
- [`DeckRepository`](mobile/app/src/main/java/io/github/chaucaaaron48/stdesk/data/DeckRepository.kt) acumula los mensajes del PC, expone el estado con `StateFlow` y envía las acciones.
- [`DeckViewModel`](mobile/app/src/main/java/io/github/chaucaaaron48/stdesk/ui/DeckViewModel.kt) prepara el estado para Compose y recibe los eventos de la interfaz.
- [`StDeskApp`](mobile/app/src/main/java/io/github/chaucaaaron48/stdesk/ui/StDeskApp.kt) muestra la pantalla de permisos, la de conexión o el panel según el estado de la app.

## Flujo de comunicación

1. La primera vez, Android escanea el QR del PC y cambia su código por un token en `POST /pair`. Después se conecta al WebSocket cifrado del PC con ese token. El puerto predeterminado es `8765` y la ruta es `/ws`. El protocolo documenta la conexión por red local y por USB mediante `adb reverse`.
2. El PC envía `hello` con la versión y el catálogo de acciones, y mensajes `state` con el estado disponible.
3. Al pulsar «Siguiente» en una tarjeta, Android envía `invoke` con la acción `media.next` y la aplicación de destino en `source`. El servidor dirige la orden al plugin Media.
4. El PC devuelve un mensaje `result` con el resultado de la orden. Los cambios de reproducción o volumen se publican mediante `state`.

Los temas actuales incluyen `media.nowPlaying` para la sesión activa, `media.sessions` para las sesiones multimedia y `audio.sessions` para el nivel y el silencio por aplicación, `pip.window` para la ventana flotante del navegador y `discord.voice` para la llamada de Discord. El vídeo de esa ventana va por un WebSocket aparte, `/video/pip`, para no retrasar los mensajes de estado. [Protocolo v1](protocol/PROTOCOL.md)

## Estado de la rama `disenioApp`

La pantalla principal se está rediseñando como un panel multimedia por aplicación. El carrusel y el dock se generan a partir de las sesiones que detecta Windows. Cada tarjeta abre un detalle con controles de reproducción y, si hay una sesión de audio asociada, controles de volumen. La pantalla incluye un modo reloj que se activa tras 45 segundos de inactividad. [HomeScreen](mobile/app/src/main/java/io/github/chaucaaaron48/stdesk/ui/home/HomeScreen.kt)

La pantalla principal se compone directamente en Android a partir de `media.sessions` y `audio.sessions`. Los datos del PC determinan las tarjetas disponibles y Compose determina su presentación y sus controles. Cada integración nueva tendrá su propio diseño en Compose. El protocolo ya no incluye el mensaje `layout`.

## Extensión del proyecto

Para añadir una integración se crea un proyecto que referencia `STDesk.Core`, se implementa `IIntegration` y se registran sus dependencias en [`Program.cs`](server/src/STDesk.Server/Program.cs). La integración puede publicar sus propios temas de estado y exponer acciones a través del protocolo existente. Para mostrar sus controles en el teléfono se añade su pantalla en Compose.

La [hoja de ruta](README.md#hoja-de-ruta) contempla integraciones como Todoist, Discord y monitores, además de un editor de layout, descubrimiento en red y una app de bandeja para Windows.

El repositorio incluye [pruebas del servidor y los plugins](server/tests) y [pruebas unitarias de Android](mobile/app/src/test) para el protocolo, el repositorio, la reconexión, el emparejamiento y el ViewModel.
