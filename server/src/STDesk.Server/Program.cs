// ─────────────────────────────────────────────────────────────────────────────
// Punto de entrada (el "main" del programa).
//
// Este archivo NO contiene lógica: solo ARMA las piezas (las registra en el contenedor de
// inyección de dependencias) y arranca el servidor. Es la "raíz de composición": el único lugar
// del programa que sabe qué implementación concreta se usa para cada interfaz.
// ─────────────────────────────────────────────────────────────────────────────

using System.Security.Cryptography.X509Certificates;
using STDesk.Core.Assets;
using STDesk.Core.State;
using STDesk.Integrations.Audio;
using STDesk.Integrations.Discord;
using STDesk.Integrations.Media;
using STDesk.Integrations.PictureInPicture;
using STDesk.Server.Actions;
using STDesk.Server.Assets;
using STDesk.Server.Configuration;
using STDesk.Server.Connections;
using STDesk.Server.Hosting;
using STDesk.Server.Integrations;
using STDesk.Server.Logging;
using STDesk.Server.Security;
using STDesk.Server.State;
using STDesk.Server.Ui;
using STDesk.Server.Video;
using STDesk.Server.WebSockets;

// Los títulos de canciones pueden traer tildes, emojis, japonés... (ver ConsoleAttachment).
ConsoleAttachment.UseUtf8();

// --emparejar, --dispositivos, --olvidar-dispositivo(s) son de STDesk: se quitan antes de
// dárselos a ASP.NET Core.
StartupArguments startup = StartupArguments.Parse(args);
if (startup.Error is not null)
{
    ConsoleAttachment.EnsureConsole();
    Console.Error.WriteLine(startup.Error);
    return 2;
}

// ── Instancia única ──────────────────────────────────────────────────────────
// Si ya hay un STDesk en marcha, esta copia le pasa su orden (abrir, emparejar, olvidar un
// móvil...) y termina: así no chocan en el puerto y los cambios de móviles llegan al servidor
// que los usa. La marca se suelta al salir de aquí (Main no es async: mismo hilo).
using SingleInstance? instance = SingleInstance.TryAcquire();
if (instance is null)
{
    ConsoleAttachment.EnsureConsole();
    return RunningInstance.Forward(startup, InstanceChannel.DefaultPipeName, Console.Out, Console.Error);
}

// STDesk solo escucha en su puerto (ver ConfigureKestrel). Visual Studio pone 5000/5001 en
// ASPNETCORE_URLS, y Kestrel los ignora con un aviso en cada arranque. Se quitan del entorno de
// este proceso antes de crear el builder, que es cuando ASP.NET Core los lee.
foreach (string variable in (string[])["ASPNETCORE_URLS", "DOTNET_URLS", "ASPNETCORE_HTTP_PORTS",
    "ASPNETCORE_HTTPS_PORTS", "DOTNET_HTTP_PORTS", "DOTNET_HTTPS_PORTS"])
{
    Environment.SetEnvironmentVariable(variable, null);
}

var builder = WebApplication.CreateBuilder(new WebApplicationOptions
{
    Args = startup.Remaining,
    // appsettings.json junto al programa, no en la carpeta actual: al arrancar con Windows la
    // carpeta actual es otra (p. ej. System32).
    ContentRootPath = AppContext.BaseDirectory,
});

// Datos privados de este PC (p. ej. el Client Secret de Discord). Este archivo está en
// .gitignore: nunca se sube al repositorio. Sus valores pisan los de appsettings.json.
builder.Configuration.AddJsonFile("appsettings.Local.json", optional: true, reloadOnChange: false);

// ── Configuración ────────────────────────────────────────────────────────────
// Se lee la sección "Server" de appsettings.json; si falta, se usan los valores por defecto.
ServerOptions serverOptions =
    builder.Configuration.GetSection(ServerOptions.SectionName).Get<ServerOptions>() ?? new ServerOptions();

builder.Services.AddSingleton(serverOptions);

// ── Seguridad ────────────────────────────────────────────────────────────────
// Certificado propio (cifra la conexión) y lista de móviles emparejados, ambos guardados con
// DPAPI en %LOCALAPPDATA%\STDesk. El certificado se crea la primera vez y no cambia.
X509Certificate2 certificate = new CertificateStore(CertificateStore.DefaultPath).LoadOrCreate();
var pairedDevices = new PairedDeviceStore(PairedDeviceStore.DefaultPath, TimeProvider.System);
var deviceConnections = new DeviceConnections();
var deviceRevoker = new DeviceRevoker(pairedDevices, deviceConnections);

// --dispositivos: solo muestra la lista; el servidor no arranca.
if (startup.ListDevices)
{
    ConsoleAttachment.EnsureConsole();
    DeviceCommands.PrintList(pairedDevices.List(), Console.Out);
    return 0;
}

if (startup.ForgetDevices)
{
    deviceRevoker.RevokeAll();
}
else if (startup.ForgetDevice is not null)
{
    ConsoleAttachment.EnsureConsole();
    if (!DeviceCommands.ForgetOne(pairedDevices, deviceRevoker, startup.ForgetDevice, Console.Out))
    {
        // No se encontró o es ambiguo: mejor no arrancar, para que el aviso no pase desapercibido.
        return 1;
    }
}

builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton(pairedDevices);
builder.Services.AddSingleton(deviceConnections);
builder.Services.AddSingleton(deviceRevoker);
builder.Services.AddSingleton<PairingSession>();
builder.Services.AddSingleton<PairingEndpoint>();
builder.Services.AddSingleton(new PairingOptions(
    startup.ForcePairing, serverOptions.Port, CertificateStore.FingerprintOf(certificate)));
// Una sola instancia que es a la vez servicio en segundo plano y "emparejar ahora" para el icono.
builder.Services.AddSingleton<PairingService>();
builder.Services.AddSingleton<IPairingTrigger>(services => services.GetRequiredService<PairingService>());
builder.Services.AddHostedService(services => services.GetRequiredService<PairingService>());

// ── Segundo plano ────────────────────────────────────────────────────────────
// Icono junto al reloj, "Iniciar con Windows" y el canal por el que otras copias de STDesk
// le pasan sus órdenes a esta (ver SingleInstance).
var startupRegistration = new StartupRegistration(new RegistryRunKey(), StartupRegistration.DefaultExecutablePath);
startupRegistration.UpdatePathIfMoved();
builder.Services.AddSingleton(startupRegistration);
builder.Services.AddSingleton(services => new TrayIcon(
    services.GetRequiredService<IPairingTrigger>(),
    startupRegistration,
    pairedDevices,
    services.GetRequiredService<IHostApplicationLifetime>(),
    services.GetRequiredService<ILogger<TrayIcon>>(),
    FileLoggerProvider.DefaultDirectory));
builder.Services.AddSingleton<IUserNotifier>(services => services.GetRequiredService<TrayIcon>());
builder.Services.AddHostedService(services => services.GetRequiredService<TrayIcon>());
builder.Services.AddSingleton<InstanceCommandHandler>();
builder.Services.AddHostedService(services => new InstanceServer(
    InstanceChannel.DefaultPipeName,
    services.GetRequiredService<InstanceCommandHandler>(),
    services.GetRequiredService<ILogger<InstanceServer>>()));

// Escucha en TODAS las interfaces de red (no solo localhost) para que el teléfono pueda
// conectarse por Wi-Fi, siempre cifrado (wss://, https://) con el certificado propio.
builder.WebHost.ConfigureKestrel(kestrel =>
    kestrel.ListenAnyIP(serverOptions.Port, listen => listen.UseHttps(certificate)));

// Logs a un archivo por día en %LOCALAPPDATA%\STDesk\logs (en segundo plano no hay consola) y,
// si hay consola (Debug o lanzado desde una terminal), también en ella, en una línea con hora:
// "12:30:05 info: ... Client connected from 192.168.1.20".
builder.Logging.ClearProviders();
builder.Logging.AddProvider(new FileLoggerProvider(FileLoggerProvider.DefaultDirectory, TimeProvider.System));
if (ConsoleAttachment.HasConsole)
{
    builder.Logging.AddSimpleConsole(console =>
    {
        console.SingleLine = true;
        console.TimestampFormat = "HH:mm:ss ";
    });
}

// ── Núcleo (microkernel) ─────────────────────────────────────────────────────
// Singleton = una única instancia compartida durante toda la vida del programa.
builder.Services.AddSingleton<ConnectionManager>();
builder.Services.AddSingleton<StateHub>();
// Las integraciones piden un IStatePublisher; se les entrega el mismo StateHub.
builder.Services.AddSingleton<IStatePublisher>(services => services.GetRequiredService<StateHub>());
builder.Services.AddSingleton<ActionDispatcher>();
// Imágenes (carátulas) que el teléfono descarga por HTTP. Las integraciones piden un IAssetStore.
builder.Services.AddSingleton<MemoryAssetStore>();
builder.Services.AddSingleton<IAssetStore>(services => services.GetRequiredService<MemoryAssetStore>());
builder.Services.AddSingleton<WebSocketEndpoint>();
builder.Services.AddHostedService<IntegrationHost>();

// ── Integraciones (plugins) ──────────────────────────────────────────────────
// Añadir una aplicación nueva (Todoist, Discord, monitores...) = crear su proyecto y añadir
// UNA línea aquí. El resto del núcleo no se toca.
builder.Services.AddMediaIntegration();
builder.Services.AddAudioIntegration();
builder.Services.AddPictureInPictureIntegration();
builder.Services.AddDiscordIntegration(
    builder.Configuration.GetSection(DiscordOptions.SectionName).Get<DiscordOptions>() ?? new DiscordOptions());

// Vídeo en directo que ofrecen las integraciones (p. ej. la ventana flotante del navegador).
builder.Services.AddSingleton<VideoEndpoint>();

// ── Pipeline HTTP ────────────────────────────────────────────────────────────
var app = builder.Build();

// Antes que todo lo demás: sin el token de un móvil emparejado no se llega a ningún endpoint
// (salvo "/" y "/pair"). Ver DeviceAuthenticationMiddleware.
app.UseMiddleware<DeviceAuthenticationMiddleware>();

app.UseWebSockets(new WebSocketOptions
{
    // Ping automático cada 15 s: detecta teléfonos que desaparecieron sin cerrar la conexión
    // (Wi-Fi caído, batería agotada) y mantiene vivas las conexiones a través del router.
    KeepAliveInterval = TimeSpan.FromSeconds(15),
});

// Ruta de diagnóstico: abrir https://localhost:8765/ en el navegador para saber si está vivo
// (el navegador avisará del certificado propio; es normal).
app.MapGet("/", () => "STDesk server is running.");

// Imágenes publicadas por las integraciones (p. ej. carátulas). El id depende del contenido,
// así que una URL siempre devuelve la misma imagen: el teléfono puede guardarla en caché.
// "private": solo la caché del propio móvil; un proxy o caché compartida no debe guardar
// imágenes que exigen token.
app.MapGet("/assets/{id}", (string id, MemoryAssetStore store, HttpContext context) =>
{
    if (!store.TryGet(id, out Asset? asset) || asset is null)
    {
        return Results.NotFound();
    }

    context.Response.Headers.CacheControl = "private, max-age=31536000, immutable";
    return Results.Bytes(asset.Content, asset.ContentType);
});

// Emparejamiento: el móvil cambia el código del QR por su token.
app.MapPost(PairingEndpoint.Path, (PairRequest? request, PairingEndpoint endpoint, HttpContext context) =>
    endpoint.Handle(request, RemoteAddress.Of(context)));

// El endpoint WebSocket: la instancia de WebSocketEndpoint la entrega el contenedor.
app.Map(serverOptions.WebSocketPath, (HttpContext context, WebSocketEndpoint endpoint) => endpoint.HandleAsync(context));

// Vídeo de una integración: cada fotograma es un mensaje binario con un JPEG.
app.Map("/video/{id}", (string id, HttpContext context, VideoEndpoint endpoint) => endpoint.HandleAsync(context, id));

app.Lifetime.ApplicationStarted.Register(() =>
{
    ILogger logger = app.Services.GetRequiredService<ILoggerFactory>().CreateLogger("STDesk");
    if (startup.ForgetDevices)
    {
        logger.PairedDevicesForgotten();
    }

    StartupBanner.Print(logger, serverOptions);
});

app.Run();
return 0;
