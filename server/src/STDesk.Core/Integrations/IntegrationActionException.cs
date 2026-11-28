namespace STDesk.Core.Integrations;

/// <summary>
/// Error "esperado" dentro de una acción (argumento inválido, servicio externo no disponible...).
/// </summary>
/// <remarks>
/// El núcleo envía el mensaje de ESTA excepción tal cual al teléfono. Cualquier otra excepción
/// se considera un fallo interno: se registra en el log y al teléfono le llega un mensaje genérico,
/// para no filtrar detalles internos (rutas, trazas de pila...).
/// </remarks>
public sealed class IntegrationActionException : Exception
{
    public IntegrationActionException()
    {
    }

    public IntegrationActionException(string message)
        : base(message)
    {
    }

    public IntegrationActionException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
