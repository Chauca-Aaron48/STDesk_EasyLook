using System.Text.Json;
using STDesk.Server.Configuration;

namespace STDesk.Server.Layout;

/// <summary>
/// Carga el layout de la app móvil (server-driven UI) desde un archivo JSON.
/// </summary>
/// <remarks>
/// Fase 1: un archivo fijo junto al ejecutable; para cambiar el diseño se edita layout.json y se
/// reinicia el servidor, sin recompilar el servidor ni la app. En fases posteriores, el layout se
/// podrá editar desde el propio teléfono.
///
/// El servidor NO interpreta el contenido; solo comprueba que es JSON válido y lo reenvía.
/// </remarks>
internal sealed class LayoutProvider
{
    public LayoutProvider(ServerOptions options)
    {
        string path = Path.Combine(AppContext.BaseDirectory, options.LayoutFile);

        using FileStream stream = File.OpenRead(path);
        using JsonDocument document = JsonDocument.Parse(stream);

        // Clone(): copia los datos fuera del JsonDocument, que se libera al salir del "using".
        // Es como copiar un valor antes de que su dueño haga delete.
        Layout = document.RootElement.Clone();
    }

    public JsonElement Layout { get; }
}
