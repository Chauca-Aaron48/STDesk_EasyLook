# Privacidad

STDesk funciona entre tu PC y tu teléfono. No tiene servidores propios, no crea cuentas y no incluye analíticas, publicidad ni rastreadores.

## Qué datos usa

| Función | Qué lee en el PC | Dónde acaba |
|---|---|---|
| Música y vídeo | Qué suena en cada app (título, artista, carátula y estado de reproducción) | Se envía a tu teléfono. Las carátulas se guardan solo en memoria mientras el servidor y la app están abiertos |
| Volumen | El volumen y el silencio de cada app (el mezclador de Windows) | Se envía a tu teléfono |
| Imagen en imagen | La ventana flotante del navegador, como vídeo | Se envía a tu teléfono mientras lo ves. No se graba |
| Discord (opcional) | Tu canal de voz: nombres, fotos de perfil, quién habla, micrófono, auriculares y volumen de cada persona | Se envía a tu teléfono. Las fotos se guardan solo en memoria |

Todo esto viaja por tu red local (o por USB) **cifrado** y solo hacia los teléfonos que tú has emparejado.

## Qué sale a internet

Solo dos cosas, y solo si activas Discord:

- **Autorización de Discord**: la primera vez, el PC pide a Discord (`discord.com`) un permiso para controlar tu voz (`rpc`, `rpc.voice.read` y `rpc.voice.write`) y después lo renueva.
- **Fotos de perfil**: el PC las descarga del servidor de imágenes de Discord (`cdn.discordapp.com`).

Además, el escáner de QR del teléfono es de **Google Play Services**. Google lo descarga al instalar la app y lee el QR en el propio teléfono: STDesk no recibe ni envía la imagen de la cámara. El tratamiento que haga Google se rige por su propia política de privacidad.

## Qué se guarda y dónde

**En el PC**, en `%LOCALAPPDATA%\STDesk`. Los archivos `.bin` van cifrados con tu cuenta de Windows (DPAPI): solo tu usuario, en ese PC, puede leerlos.

| Archivo | Contenido |
|---|---|
| `certificate.bin` | El certificado propio del PC, que cifra la conexión |
| `devices.bin` | Los teléfonos emparejados: nombre, fecha y el *hash* de su token (no el token) |
| `discord-token.bin` | El permiso de Discord, si lo activaste |
| `WebView2\` | Datos internos del motor de la ventana de emparejamiento (caché). No contiene el código ni el token |
| `logs\` | Registros del servidor, un archivo por día, sin cifrar. Se borran solos a los 7 días. Incluyen la IP y el nombre de los teléfonos que se conectan, las acciones que envían, lo que suena (título y app) y tu nombre de usuario de Discord si lo activaste. Nunca los tokens ni los códigos de emparejamiento |

Si activas **Iniciar con Windows**, se añade el valor `STDesk` (la ruta del programa) en `HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Run`. Se quita al desmarcar la opción.

**En el teléfono**, en los datos privados de la app:

- El emparejamiento: la IP del PC, la huella de su certificado y el token. El token va cifrado con una clave del Android Keystore que no sale del teléfono. No se incluye en las copias de seguridad de Android.
- El orden de las apps en el dock.

## Cómo quitar el acceso

| Quiero… | Cómo |
|---|---|
| Quitar el acceso a un teléfono perdido | Mira su nombre o id con `--dispositivos` y ejecuta `--olvidar-dispositivo <nombre o id>`. Si el servidor está en marcha, se aplica en él al momento y corta sus conexiones. Los demás siguen emparejados |
| Que ningún teléfono pueda conectarse | Ejecuta `--olvidar-dispositivos`. Cada teléfono tendrá que escanear un QR nuevo |
| Que STDesk no arranque solo | Desmarca **Iniciar con Windows** en el icono, o desactívalo en *Administrador de tareas → Aplicaciones de inicio* |
| Quitar el permiso de Discord | Borra `%LOCALAPPDATA%\STDesk\discord-token.bin` o revoca la app en Discord: *Ajustes de usuario → Aplicaciones autorizadas* |
| Borrar todo lo del PC | Borra la carpeta `%LOCALAPPDATA%\STDesk`. La próxima vez se crea un certificado nuevo y hay que emparejar de nuevo |
| Borrar todo lo del teléfono | Desinstala la app o borra sus datos en *Ajustes → Apps → STDesk → Almacenamiento* |
