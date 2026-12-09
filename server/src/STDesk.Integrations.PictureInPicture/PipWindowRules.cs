namespace STDesk.Integrations.PictureInPicture;

/// <summary>Datos de una ventana de nivel superior que se usan para reconocer la flotante.</summary>
internal readonly record struct WindowCandidate(
    string ProcessName,
    string Title,
    bool IsVisible,
    bool IsMinimized,
    bool IsCloaked,
    bool IsTopmost,
    int Width,
    int Height);

/// <summary>
/// Reglas para reconocer la ventana de imagen en imagen de un navegador. Son lógica pura (sin
/// Windows), así que se prueban con datos inventados.
/// </summary>
/// <remarks>
/// No se busca por el título, porque cambia con el idioma ("Picture in picture", "Imagen en
/// imagen"...). Lo que tienen en común Chrome, Edge, Brave y Firefox es que la ventana flotante
/// es la única ventana del navegador que está siempre encima (topmost) y tiene título.
/// </remarks>
internal static class PipWindowRules
{
    /// <summary>Procesos de navegador con imagen en imagen (sin ".exe", en minúsculas).</summary>
    public static readonly IReadOnlySet<string> Browsers = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        "brave", "chrome", "msedge", "opera", "vivaldi", "firefox",
    };

    /// <summary>Tamaño mínimo: descarta burbujas y avisos pequeños que también están encima.</summary>
    public const int MinWidth = 160;

    public const int MinHeight = 90;

    public static bool IsPictureInPicture(WindowCandidate window) =>
        window.IsVisible &&
        !window.IsMinimized &&
        !window.IsCloaked &&
        window.IsTopmost &&
        !string.IsNullOrWhiteSpace(window.Title) &&
        window.Width >= MinWidth &&
        window.Height >= MinHeight &&
        Browsers.Contains(window.ProcessName);
}
