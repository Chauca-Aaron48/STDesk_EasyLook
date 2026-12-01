using STDesk.Integrations.Audio.Ports;

namespace STDesk.Integrations.Audio;

/// <summary>Datos del topic "audio.sessions": todas las apps del mezclador.</summary>
/// <remarks>
/// La lista va dentro de un objeto (y no sola) para poder añadir campos en el futuro
/// sin romper el protocolo.
/// </remarks>
public sealed record AudioSessionsState(IReadOnlyList<AudioSessionInfo> Sessions);
