namespace STDesk.Core.Integrations;

/// <summary>
/// Contrato que toda integración (plugin) debe cumplir: Spotify, volumen, Todoist, Discord...
/// </summary>
/// <remarks>
/// Es el "puerto" principal del microkernel: el núcleo solo conoce esta interfaz y nunca
/// las clases concretas. Añadir una aplicación nueva = escribir una clase que la implemente.
///
/// Equivalente en C++: una clase abstracta con métodos virtuales puros.
/// <code>
/// class IIntegration {
/// public:
///     virtual std::string Id() const = 0;
///     virtual ~IIntegration() = default;
/// };
/// </code>
/// </remarks>
public interface IIntegration
{
    /// <summary>
    /// Identificador único y estable, en camelCase (p. ej. "media").
    /// Sirve de prefijo para acciones y estados: "media.next", "media.nowPlaying".
    /// No debe cambiar nunca: la app móvil y los layouts guardados dependen de él.
    /// </summary>
    string Id { get; }

    /// <summary>Nombre legible para mostrar al usuario (p. ej. "Media").</summary>
    string DisplayName { get; }

    /// <summary>Acciones que el teléfono puede invocar en esta integración.</summary>
    IReadOnlyList<IntegrationAction> Actions { get; }

    /// <summary>
    /// Trabajo en segundo plano mientras el servidor esté vivo (p. ej. vigilar qué canción
    /// suena y publicar el estado). El núcleo lo ejecuta aislado: si lanza una excepción,
    /// se registra y se reinicia sin afectar a las demás integraciones.
    /// </summary>
    /// <remarks>
    /// Tiene implementación por defecto (método de interfaz con cuerpo, algo que C++ no permite
    /// en una clase abstracta pura): las integraciones que solo ejecutan acciones no lo sobrescriben.
    /// </remarks>
    Task RunAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
