using STDesk.Integrations.Media.Ports;

namespace STDesk.Integrations.Media;

/// <summary>
/// Regla del "filtro de app" del protocolo (ver protocol/PROTOCOL.md): elige la sesión a la
/// que se refiere un texto como "spotify" o "brave".
/// </summary>
/// <remarks>
/// <c>static</c>: no guarda estado, solo calcula (como una función libre en C++).
/// </remarks>
public static class MediaSourceFilter
{
    /// <summary>
    /// Devuelve la sesión cuyo <see cref="MediaSessionInfo.SourceApp"/> contiene
    /// <paramref name="source"/>, sin distinguir mayúsculas. Si encajan varias, se prefiere la
    /// actual; si no, la primera de la lista. <c>null</c> si ninguna encaja.
    /// </summary>
    public static MediaSessionInfo? FindSession(IReadOnlyList<MediaSessionInfo> sessions, string source)
    {
        ArgumentNullException.ThrowIfNull(sessions);
        ArgumentException.ThrowIfNullOrWhiteSpace(source);

        MediaSessionInfo? firstMatch = null;
        foreach (MediaSessionInfo session in sessions)
        {
            if (!session.SourceApp.Contains(source, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            if (session.IsCurrent)
            {
                return session;
            }

            firstMatch ??= session; // ??= asigna solo si aún es null
        }

        return firstMatch;
    }
}
