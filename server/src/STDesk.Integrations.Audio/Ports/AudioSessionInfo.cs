namespace STDesk.Integrations.Audio.Ports;

/// <summary>
/// Una app del mezclador de volumen de Windows (una de sus barras).
/// </summary>
/// <param name="App">Nombre del proceso, tal como lo muestra el mezclador ("Spotify", "brave").</param>
/// <param name="Level">Volumen de la app de 0 a 100, relativo al volumen general.</param>
/// <param name="IsMuted">true si la app está silenciada.</param>
/// <remarks>
/// Si una app tiene varias sesiones de audio (p. ej. varias pestañas de Brave), el adaptador
/// las agrupa en un solo <see cref="AudioSessionInfo"/>.
/// </remarks>
public sealed record AudioSessionInfo(string App, int Level, bool IsMuted);
