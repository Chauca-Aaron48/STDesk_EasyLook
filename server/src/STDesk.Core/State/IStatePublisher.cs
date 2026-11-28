namespace STDesk.Core.State;

/// <summary>
/// Canal por el que las integraciones envían su estado al teléfono (PC → teléfono).
/// </summary>
/// <remarks>
/// Las integraciones no saben nada de WebSocket ni de cuántos teléfonos hay conectados:
/// solo publican "el estado actual de X es Y". El núcleo se encarga de:
///   • descartar publicaciones idénticas a la anterior (no se reenvía lo que no cambió),
///   • recordar el último valor para enviárselo a los teléfonos que se conecten después,
///   • distribuirlo a todos los clientes conectados.
/// </remarks>
public interface IStatePublisher
{
    /// <summary>Publica el valor más reciente de un topic.</summary>
    /// <param name="topic">
    /// Nombre del dato, con el id de la integración como prefijo: "media.nowPlaying".
    /// </param>
    /// <param name="data">Cualquier objeto serializable a JSON (normalmente un <c>record</c>).</param>
    void Publish(string topic, object data);
}
