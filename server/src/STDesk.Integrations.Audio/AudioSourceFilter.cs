using STDesk.Integrations.Audio.Ports;

namespace STDesk.Integrations.Audio;

/// <summary>
/// Busca la app que corresponde a un filtro "source" ("spotify", "brave"...).
/// </summary>
/// <remarks>
/// Misma regla que en la integración de media: el filtro se busca dentro del nombre sin
/// distinguir mayúsculas. Así un mismo "source" sirve para la música y para el volumen.
/// </remarks>
public static class AudioSourceFilter
{
    /// <summary>
    /// La sesión cuyo nombre coincide exactamente con el filtro o, si no hay, la primera que
    /// lo contiene. null si ninguna encaja.
    /// </summary>
    public static AudioSessionInfo? FindSession(IEnumerable<AudioSessionInfo> sessions, string source)
    {
        ArgumentNullException.ThrowIfNull(sessions);

        // Se materializa una vez para poder recorrerla dos veces.
        List<AudioSessionInfo> candidates = sessions
            .Where(session => session.App.Contains(source, StringComparison.OrdinalIgnoreCase))
            .ToList();

        // Coincidencia exacta primero: con "brave" se prefiere "brave" antes que "BraveUpdate".
        return candidates.Find(session => session.App.Equals(source, StringComparison.OrdinalIgnoreCase))
            ?? candidates.FirstOrDefault();
    }
}
