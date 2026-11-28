namespace STDesk.Server.Configuration;

/// <summary>
/// Configuración del servidor. Se lee de la sección "Server" de appsettings.json, así que se
/// puede cambiar el puerto sin recompilar. Los valores de aquí son los usados por defecto.
/// </summary>
internal sealed class ServerOptions
{
    public const string SectionName = "Server";

    /// <summary>Puerto TCP en el que escucha el servidor.</summary>
    public int Port { get; set; } = 8765;

    /// <summary>Ruta del endpoint WebSocket: ws://IP:Puerto/ws</summary>
    public string WebSocketPath { get; set; } = "/ws";

    /// <summary>
    /// Tamaño máximo de un mensaje entrante. Protege la memoria del servidor frente a clientes
    /// defectuosos o maliciosos que envíen mensajes enormes.
    /// </summary>
    public int MaxMessageBytes { get; set; } = 64 * 1024;

    /// <summary>Archivo con el layout de la app móvil (relativo a la carpeta del ejecutable).</summary>
    public string LayoutFile { get; set; } = "layout.json";
}
