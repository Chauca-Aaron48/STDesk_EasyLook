namespace STDesk.Integrations.Media.Ports;

/// <summary>
/// Puerto (arquitectura hexagonal): lo que la integración NECESITA del sistema para funcionar.
/// </summary>
/// <remarks>
/// La lógica de <see cref="MediaIntegration"/> solo conoce esta interfaz. Gracias a eso:
///   • en los tests se sustituye por una implementación falsa, sin Spotify ni Windows;
///   • para soportar Linux/macOS bastaría con escribir otro adaptador.
///
/// El puerto es deliberadamente "tonto": lista sesiones y ejecuta comandos sobre una sesión
/// exacta. Las reglas del protocolo (buscar "spotify" sin distinguir mayúsculas, preferir la
/// sesión actual...) viven en la integración, donde se pueden probar sin Windows.
/// </remarks>
public interface IMediaController
{
    /// <summary>
    /// Lee todas las sesiones multimedia abiertas. Como mucho una tiene
    /// <see cref="MediaSessionInfo.IsCurrent"/> a true. Lista vacía si no hay ninguna.
    /// </summary>
    Task<IReadOnlyList<MediaSessionInfo>> GetSessionsAsync(CancellationToken cancellationToken);

    /// <summary>Envía un comando de reproducción.</summary>
    /// <param name="command">Qué hacer.</param>
    /// <param name="sourceApp">
    /// <see cref="MediaSessionInfo.SourceApp"/> EXACTO de la sesión destino, o <c>null</c> para la
    /// sesión actual. Con <c>null</c>, si no hay sesión o la app rechaza el comando, se simula la
    /// tecla multimedia equivalente.
    /// </param>
    /// <param name="cancellationToken">Permite abortar la operación.</param>
    /// <returns>
    /// false si se indicó <paramref name="sourceApp"/> y esa sesión ya no existe o rechazó el
    /// comando. Con <c>null</c> siempre devuelve true (el respaldo con teclas no se puede comprobar).
    /// </returns>
    Task<bool> SendAsync(MediaCommand command, string? sourceApp, CancellationToken cancellationToken);
}
