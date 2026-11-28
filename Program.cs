using System.Net;
using System.Net.WebSockets;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using Windows.Media.Control;

Console.OutputEncoding = Encoding.UTF8;

// ───────────── Configuración del servidor ─────────────
const int PUERTO = 8765;

var builder = WebApplication.CreateBuilder(args);
builder.WebHost.UseUrls($"http://0.0.0.0:{PUERTO}");   // escucha en toda la red local
builder.Logging.SetMinimumLevel(LogLevel.Warning);       // menos ruido en la consola

var app = builder.Build();
app.UseWebSockets();

// Ruta simple para comprobar que el servidor está vivo
app.MapGet("/", () => "STDesk_EL funcionando ✅");

// ───────────── Conexión con el teléfono ─────────────
app.Map("/ws", async context =>
{
    if (!context.WebSockets.IsWebSocketRequest)
    {
        context.Response.StatusCode = 400;
        return;
    }

    using var ws = await context.WebSockets.AcceptWebSocketAsync();
    Clientes.Agregar(ws);
    Console.WriteLine($"📱 Cliente conectado desde {context.Connection.RemoteIpAddress}");

    var buffer = new byte[4096];
    try
    {
        while (ws.State == WebSocketState.Open)
        {
            var resultado = await ws.ReceiveAsync(new ArraySegment<byte>(buffer), CancellationToken.None);

            if (resultado.MessageType == WebSocketMessageType.Close)
            {
                await ws.CloseAsync(WebSocketCloseStatus.NormalClosure, "Adiós", CancellationToken.None);
                break;
            }

            var texto = Encoding.UTF8.GetString(buffer, 0, resultado.Count);
            ProcesarMensaje(texto);
        }
    }
    catch (WebSocketException)
    {
        // El teléfono se desconectó de golpe (Wi-Fi caído, app cerrada, etc.)
    }
    finally
    {
        Clientes.Quitar(ws);
        Console.WriteLine("📴 Cliente desconectado");
    }
});

// ───────────── PC → Teléfono: canción actual ─────────────
// Revisa cada segundo qué suena y, si cambió, se lo envía a todos los clientes.
_ = Task.Run(async () =>
{
    var manager = await GlobalSystemMediaTransportControlsSessionManager.RequestAsync();
    string ultimoEstado = "";

    while (true)
    {
        try
        {
            string titulo = "", artista = "", origen = "";
            bool reproduciendo = false;

            var sesion = manager.GetCurrentSession();
            if (sesion != null)
            {
                var props = await sesion.TryGetMediaPropertiesAsync();
                titulo = props.Title;
                artista = props.Artist;
                origen = sesion.SourceAppUserModelId; // ej: "Spotify.exe"
                reproduciendo = sesion.GetPlaybackInfo().PlaybackStatus
                                == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;
            }

            var estado = $"{titulo}|{artista}|{reproduciendo}";
            if (estado != ultimoEstado || Clientes.ForzarEnvio)
            {
                ultimoEstado = estado;
                Clientes.ForzarEnvio = false;
                Console.WriteLine($"🎵 {(reproduciendo ? "▶" : "⏸")} {titulo} — {artista} ({origen})");

                await Clientes.EnviarATodos(new
                {
                    tipo = "cancion",
                    titulo,
                    artista,
                    reproduciendo,
                    origen
                });
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"⚠️ Error leyendo la música: {ex.Message}");
        }

        await Task.Delay(1000);
    }
});

// ───────────── Arranque ─────────────
Console.WriteLine("🚀 STDesk_EL Server iniciado");
foreach (var ip in Dns.GetHostAddresses(Dns.GetHostName())
                      .Where(i => i.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork))
{
    Console.WriteLine($"   Conéctate desde el teléfono a: ws://{ip}:{PUERTO}/ws");
}

app.Run();

// ───────────── Teléfono → PC: procesar órdenes ─────────────
void ProcesarMensaje(string texto)
{
    try
    {
        using var doc = JsonDocument.Parse(texto);
        var accion = doc.RootElement.GetProperty("accion").GetString();
        Console.WriteLine($"📩 Acción recibida: {accion}");

        switch (accion)
        {
            case "play_pausa":    Teclas.Presionar(Teclas.PLAY_PAUSA); break;
            case "siguiente":     Teclas.Presionar(Teclas.SIGUIENTE);  break;
            case "anterior":      Teclas.Presionar(Teclas.ANTERIOR);   break;
            case "subir_volumen": Teclas.Presionar(Teclas.VOL_ARRIBA); break;
            case "bajar_volumen": Teclas.Presionar(Teclas.VOL_ABAJO);  break;
            case "silenciar":     Teclas.Presionar(Teclas.SILENCIO);   break;
            default: Console.WriteLine("❓ Acción desconocida"); break;
        }
    }
    catch (Exception ex)
    {
        Console.WriteLine($"⚠️ Mensaje inválido: {ex.Message}");
    }
}

// ───────────── Clases de apoyo ─────────────

/// <summary>Lleva la lista de teléfonos conectados y les envía mensajes.</summary>
static class Clientes
{
    static readonly List<WebSocket> lista = new();
    static readonly object candado = new();

    // Cuando alguien se conecta, forzamos un envío para que reciba la canción actual
    public static volatile bool ForzarEnvio;

    public static void Agregar(WebSocket ws)
    {
        lock (candado) lista.Add(ws);
        ForzarEnvio = true;
    }

    public static void Quitar(WebSocket ws)
    {
        lock (candado) lista.Remove(ws);
    }

    public static async Task EnviarATodos(object datos)
    {
        var bytes = JsonSerializer.SerializeToUtf8Bytes(datos);
        WebSocket[] copia;
        lock (candado) copia = lista.ToArray();

        foreach (var ws in copia)
        {
            if (ws.State != WebSocketState.Open) continue;
            try
            {
                await ws.SendAsync(new ArraySegment<byte>(bytes), WebSocketMessageType.Text, true, CancellationToken.None);
            }
            catch { /* si falla uno, seguimos con los demás */ }
        }
    }
}

/// <summary>Simula las teclas multimedia del teclado (funciona con Spotify, YouTube, etc.).</summary>
static class Teclas
{
    public const byte PLAY_PAUSA = 0xB3;
    public const byte SIGUIENTE  = 0xB0;
    public const byte ANTERIOR   = 0xB1;
    public const byte VOL_ARRIBA = 0xAF;
    public const byte VOL_ABAJO  = 0xAE;
    public const byte SILENCIO   = 0xAD;

    const uint KEYEVENTF_EXTENDEDKEY = 0x0001;
    const uint KEYEVENTF_KEYUP       = 0x0002;

    [DllImport("user32.dll")]
    static extern void keybd_event(byte bVk, byte bScan, uint dwFlags, UIntPtr dwExtraInfo);

    public static void Presionar(byte tecla)
    {
        keybd_event(tecla, 0, KEYEVENTF_EXTENDEDKEY, UIntPtr.Zero);                   // presionar
        keybd_event(tecla, 0, KEYEVENTF_EXTENDEDKEY | KEYEVENTF_KEYUP, UIntPtr.Zero); // soltar
    }
}
