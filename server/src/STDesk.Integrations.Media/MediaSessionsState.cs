using STDesk.Integrations.Media.Ports;

namespace STDesk.Integrations.Media;

/// <summary>Datos del topic "media.sessions": todas las apps que reproducen a la vez.</summary>
/// <param name="Sessions">Una entrada por app; lista vacía si no hay ninguna.</param>
/// <remarks>
/// La lista va dentro de un objeto (y no suelta) para poder añadir campos en el futuro sin
/// romper el protocolo. Se serializa como <c>{"sessions":[...]}</c>.
/// </remarks>
public sealed record MediaSessionsState(IReadOnlyList<MediaSessionInfo> Sessions);
