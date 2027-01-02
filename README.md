# STDesk

[![Server CI](https://github.com/Chauca-Aaron48/STDesk_EasyLook/actions/workflows/server.yml/badge.svg)](https://github.com/Chauca-Aaron48/STDesk_EasyLook/actions/workflows/server.yml)
[![Mobile CI](https://github.com/Chauca-Aaron48/STDesk_EasyLook/actions/workflows/mobile.yml/badge.svg)](https://github.com/Chauca-Aaron48/STDesk_EasyLook/actions/workflows/mobile.yml)

Convierte un teléfono Android en un panel de control tipo Stream Deck para el PC: controla la música, el volumen y, con el tiempo, cualquier aplicación (Todoist, Discord, monitores...).

```
   [ PC Windows ]                                [ Teléfono Android ]
   STDesk.Server (C# / .NET 10)   ◀── WebSocket ──▶   App (Kotlin / Compose)
                                  cifrado · Wi-Fi o USB
```

## Arquitectura

**Microkernel (plugins)**: el núcleo no conoce ninguna aplicación concreta. Cada integración es un plugin que expone **acciones** (teléfono → PC) y publica **estado** (PC → teléfono) a través de un contrato común. Añadir una aplicación nueva consiste en crear un proyecto nuevo y registrarlo con una línea, sin tocar el núcleo.

**Ports & Adapters (hexagonal) dentro de cada plugin**: la lógica depende de interfaces (*puertos*); el código que habla con Windows o con APIs externas vive en *adaptadores* intercambiables. Así la lógica se prueba sin Spotify ni Windows, y un adaptador se puede reemplazar (p. ej. teclas de volumen → Core Audio) sin tocar nada más.

**Interfaz en la app**: el PC publica el estado de cada integración y la app decide cómo mostrarlo. Cada integración tiene su propia pantalla en Jetpack Compose.

```
server/
├── src/
│   ├── STDesk.Core/                  Contratos del microkernel (IIntegration, IStatePublisher). Sin dependencias.
│   ├── STDesk.Platform.Windows/      Adaptadores Win32 compartidos (SendInput)
│   ├── STDesk.Integrations.Media/    Plugin: reproducción y canción actual (Windows Media Session API)
│   ├── STDesk.Integrations.Audio/    Plugin: volumen del sistema
│   ├── STDesk.Integrations.PictureInPicture/  Plugin: ventana flotante del navegador en el móvil
│   ├── STDesk.Integrations.Discord/  Plugin: micrófono, auriculares y llamada de Discord (RPC local)
│   └── STDesk.Server/                Host: WebSocket, protocolo, estado, despacho de acciones
└── tests/                            xUnit
protocol/PROTOCOL.md                  Contrato de mensajes entre PC y móvil (v1)
mobile/                               App Android (Kotlin, Jetpack Compose, MVVM, Hilt)
```

### Decisiones técnicas destacadas

- **Una cola de envío por cliente** (`System.Threading.Channels`): evita envíos concurrentes sobre el mismo WebSocket y descarta mensajes viejos si el teléfono va lento.
- **Estado con deduplicación y snapshot**: solo se envía lo que cambia, y un teléfono que se conecta recibe al instante el estado actual.
- **Aislamiento de plugins**: si una integración falla, se registra el error y se reinicia sin afectar al resto.
- **Protocolo versionado** con mensajes polimórficos (`type`) y validación estricta de campos obligatorios.
- **Conexión segura**: el móvil se empareja escaneando un QR. Todo va cifrado con un certificado propio del PC, que el móvil reconoce por su huella, y cada móvil tiene su propio token. Sin token, el servidor no atiende ninguna petición.
- **Calidad**: analizadores de Microsoft y reglas de nombres aplicadas en la compilación (0 avisos), logging estructurado generado en tiempo de compilación y versiones de paquetes centralizadas.

## Requisitos

- Windows 10 (2004) o superior
- [.NET 10 SDK](https://dotnet.microsoft.com/download)

Para ejecutar una compilación dependiente del framework sin el SDK, instala ASP.NET Core Runtime y .NET Desktop Runtime 10.

## Ejecutar

```bash
cd server
dotnet run --project src/STDesk.Server
```

La primera vez, permite el acceso en el firewall de Windows en **Redes privadas**.

### En segundo plano

El servidor pone un **icono junto al reloj** (una "S" blanca sobre azul). Su menú, con clic izquierdo o derecho:

| Opción | Qué hace |
|---|---|
| **Emparejar móvil** | Abre la ventana con el QR. Si ya está abierta, la trae al frente |
| **Iniciar con Windows** | Arranca STDesk al iniciar sesión, sin ventanas (clave `Run` de tu usuario, sin permisos de administrador). Está desactivado hasta que lo marcas |
| **Abrir carpeta de registros** | Los logs, un archivo por día en `%LOCALAPPDATA%\STDesk\logs`. Se guardan 7 días |
| **Salir** | Detiene el servidor |

Solo puede haber **un STDesk en marcha**. Si lo abres otra vez, la copia nueva le pasa la orden al que ya funciona y se cierra: sin argumentos muestra un aviso, con `--emparejar` abre el QR y `--olvidar-dispositivo` revoca el teléfono en el servidor activo (corta sus conexiones al momento). Para depurar con Visual Studio, cierra antes la copia en segundo plano (**Salir** en el icono).

La compilación Debug (`dotnet run`, F5) abre una consola con los logs. La Release es una aplicación de Windows sin consola: sus comandos escriben en la terminal desde la que se lanzan, pero PowerShell no espera a que terminen. Para ver la salida en orden, usa `.\STDesk.Server.exe --dispositivos | Out-Host`.

### Emparejar el teléfono

1. Si todavía no hay ningún teléfono emparejado, se abre una **ventana con el QR**. Cada código dura 5 minutos; al caducar aparece otro. Si cierras la ventana, el código deja de valer.
2. En la app, pulsa **Escanear QR** y apunta a la ventana. La ventana muestra «¡Emparejado!» y se cierra sola.
3. Desde entonces la app se conecta sola al abrirla. Si el PC cambia de IP, escríbela en la pantalla de conexión: el emparejamiento se mantiene.

| Comando | Para qué |
|---|---|
| `dotnet run --project src/STDesk.Server -- --emparejar` | Mostrar un QR aunque ya haya teléfonos emparejados (para añadir otro; también desde el icono) |
| `dotnet run --project src/STDesk.Server -- --dispositivos` | Ver los teléfonos emparejados, con su id corto, y salir |
| `dotnet run --project src/STDesk.Server -- --olvidar-dispositivo "Pixel 8"` | Quitar el acceso a un solo teléfono (por nombre o id corto); los demás siguen emparejados. Si el nombre está repetido, no borra nada y pide el id |
| `dotnet run --project src/STDesk.Server -- --olvidar-dispositivos` | Borrar todos los emparejamientos; cada teléfono tendrá que escanear un QR nuevo |

**Emulador**: no puede escanear. Pulsa **Copiar** en la ventana y luego **Pegar enlace** en la app (solo en la versión debug).

La ventana es una página HTML/CSS ([`Ui/Pairing`](server/src/STDesk.Server/Ui/Pairing)) dentro de WebView2, el motor de Edge que ya trae Windows. Si WebView2 no está disponible, el QR y el enlace salen en la consola.

El certificado y la lista de teléfonos se guardan cifrados (DPAPI) en `%LOCALAPPDATA%\STDesk`. Detalles en [PROTOCOL.md](protocol/PROTOCOL.md#emparejamiento) y en [PRIVACY.md](PRIVACY.md).

Desde Visual Studio: abrir `server/STDesk.slnx`, elegir `STDesk.Server` como proyecto de inicio y pulsar F5.

### Discord (opcional)

1. En [discord.com/developers/applications](https://discord.com/developers/applications) crea una aplicación y, en **OAuth2**, añade el redirect `http://localhost`.
2. Copia su Client ID y su Client Secret en `server/src/STDesk.Server/appsettings.Local.json` (está en `.gitignore`, nunca se sube):

   ```json
   { "Discord": { "ClientId": "...", "ClientSecret": "..." } }
   ```

3. Con Discord abierto, arranca el servidor: la primera vez Discord pide autorizar a STDesk. El permiso se guarda cifrado (DPAPI) en `%LOCALAPPDATA%\STDesk`.

## Probar sin el teléfono

Postman (u otro cliente) tiene que emparejarse como un teléfono más. Solo hace falta la primera vez:

1. En Postman, *Settings → General*: desactiva **SSL certificate verification** (el certificado es propio del PC, no de una autoridad).
2. Arranca el servidor con `--emparejar`, pulsa **Copiar** en la ventana y quédate con el valor de `c=` del enlace.
3. Envía `POST https://localhost:8765/pair` con el cuerpo `{ "code": "<valor de c>", "deviceName": "Postman" }`. La respuesta trae un `token`.
4. Guarda la cabecera `Authorization: Bearer <token>` en Postman (por ejemplo, en la colección).

Después, con *New → WebSocket*, conecta a `wss://localhost:8765/ws` con esa cabecera y envía:

```json
{ "type": "invoke", "action": "media.next" }
```

Ver [protocol/PROTOCOL.md](protocol/PROTOCOL.md) para todos los mensajes.

## Tests

```bash
cd server
dotnet test
```

## Añadir una integración

1. Crear el proyecto `server/src/STDesk.Integrations.<Nombre>` con referencia a `STDesk.Core`.
2. Implementar `IIntegration`: id, acciones y, si publica estado, `RunAsync`.
3. Definir puertos (interfaces) para lo externo y adaptadores que los implementen.
4. Exponer un método `Add<Nombre>Integration()` que registre todo.
5. Añadir esa línea en `STDesk.Server/Program.cs`.

## Hoja de ruta

- [x] Fase 1: núcleo de plugins, protocolo v1, integraciones Media y Audio
- [x] Fase 2: app Android (Kotlin, Jetpack Compose, MVVM, Hilt)
- [ ] Fase 3: integraciones nuevas (Todoist, Discord, monitores por DDC/CI, portada del álbum, volumen exacto con Core Audio)
- [ ] Fase 4: editor de layout desde el teléfono
- [x] Conexión segura: emparejamiento con QR, cifrado TLS y token por teléfono
- [ ] App de bandeja del sistema, inicio con Windows y descubrimiento automático en la red

## Licencia

Distribuido bajo la licencia [Apache 2.0](LICENSE) © 2026 Aaron Chauca (Chauca-Aaron48). Ver [NOTICE](NOTICE) para la autoría.

Este repositorio es la única versión oficial de STDesk. Las copias o versiones modificadas por terceros no están revisadas ni respaldadas por el autor, que no se hace responsable de ellas.

STDesk es un proyecto independiente y no está afiliado, patrocinado ni respaldado por Discord, Spotify ni Microsoft. Los nombres y marcas mencionados pertenecen a sus respectivos dueños.
