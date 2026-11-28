using System.Text.Json;

namespace STDesk.Core.Integrations;

/// <summary>
/// Función que ejecuta una acción. Recibe argumentos opcionales en JSON
/// (p. ej. <c>{"level": 60}</c> para fijar el volumen) y un token de cancelación.
/// </summary>
/// <remarks>
/// Un <c>delegate</c> es un "tipo de puntero a función" con firma fija,
/// parecido a <c>std::function&lt;Task(json, token)&gt;</c> en C++.
/// </remarks>
public delegate Task ActionHandler(JsonElement? arguments, CancellationToken cancellationToken);

/// <summary>
/// Una acción concreta que expone una integración (patrón Command):
/// un nombre, una descripción y el código a ejecutar.
/// </summary>
/// <param name="Name">Nombre en camelCase, único dentro de la integración (p. ej. "next").</param>
/// <param name="Description">Texto legible que la app puede mostrar.</param>
/// <param name="Handler">Código que se ejecuta al invocar la acción.</param>
/// <remarks>
/// Un <c>record</c> es una clase de datos inmutable con igualdad por valor generada
/// automáticamente (como un <c>struct</c> de C++ con <c>operator==</c> ya escrito).
/// </remarks>
public sealed record IntegrationAction(string Name, string Description, ActionHandler Handler)
{
    /// <summary>
    /// Atajo para acciones sin argumentos, que son la mayoría (siguiente, pausa, silenciar...).
    /// </summary>
    public static IntegrationAction Create(
        string name,
        string description,
        Func<CancellationToken, Task> handler)
    {
        ArgumentNullException.ThrowIfNull(handler);
        return new IntegrationAction(name, description, (_, cancellationToken) => handler(cancellationToken));
    }
}
