using System.Collections.Frozen;
using System.Text.Json;
using STDesk.Core.Integrations;
using STDesk.Server.Logging;

namespace STDesk.Server.Actions;

/// <summary>Resultado de ejecutar una acción.</summary>
internal readonly record struct DispatchResult(bool Succeeded, string? Error)
{
    public static DispatchResult Success { get; } = new(true, null);

    public static DispatchResult Failure(string error) => new(false, error);
}

/// <summary>
/// Traduce "media.next" a la acción correspondiente y la ejecuta. Sustituye al antiguo <c>switch</c>.
/// </summary>
/// <remarks>
/// Al arrancar, recorre TODAS las integraciones registradas y construye una tabla
/// "id completo → acción". Por eso añadir un plugin nuevo no requiere tocar esta clase
/// (principio Abierto/Cerrado de SOLID).
/// </remarks>
internal sealed class ActionDispatcher
{
    // FrozenDictionary: diccionario de solo lectura optimizado para búsquedas muy rápidas.
    // Se construye una vez al arrancar y ya no cambia.
    private readonly FrozenDictionary<string, IntegrationAction> _actionsById;
    private readonly ILogger<ActionDispatcher> _logger;

    public ActionDispatcher(IEnumerable<IIntegration> integrations, ILogger<ActionDispatcher> logger)
    {
        _logger = logger;

        var actionsById = new Dictionary<string, IntegrationAction>(StringComparer.Ordinal);
        foreach (IIntegration integration in integrations)
        {
            foreach (IntegrationAction action in integration.Actions)
            {
                string actionId = BuildActionId(integration, action);

                // Dos plugins con el mismo id serían un error de programación: mejor fallar al
                // arrancar que ejecutar la acción equivocada en tiempo de ejecución.
                if (!actionsById.TryAdd(actionId, action))
                {
                    throw new InvalidOperationException($"Duplicate action id '{actionId}'.");
                }
            }
        }

        _actionsById = actionsById.ToFrozenDictionary(StringComparer.Ordinal);
    }

    /// <summary>Id completo de una acción: "integración.acción".</summary>
    public static string BuildActionId(IIntegration integration, IntegrationAction action) =>
        $"{integration.Id}.{action.Name}";

    public async Task<DispatchResult> DispatchAsync(
        string actionId,
        JsonElement? arguments,
        CancellationToken cancellationToken)
    {
        if (!_actionsById.TryGetValue(actionId, out IntegrationAction? action))
        {
            return DispatchResult.Failure($"Unknown action '{actionId}'.");
        }

        try
        {
            await action.Handler(arguments, cancellationToken);
            return DispatchResult.Success;
        }
        catch (IntegrationActionException exception)
        {
            // Error "esperado": su mensaje es seguro para mostrárselo al usuario.
            return DispatchResult.Failure(exception.Message);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            // Error inesperado: se registra completo en el log, pero al teléfono solo le llega un
            // mensaje genérico (no se filtran detalles internos).
            _logger.ActionFailed(exception, actionId);
            return DispatchResult.Failure($"Action '{actionId}' failed. See server log for details.");
        }
    }
}
