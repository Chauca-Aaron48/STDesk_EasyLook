using System.Text.Json;
using STDesk.Core.State;
using STDesk.Server.Connections;
using STDesk.Server.Protocol;

namespace STDesk.Server.State;

/// <summary>
/// Implementación de <see cref="IStatePublisher"/>: guarda el último valor de cada topic y lo
/// distribuye a los teléfonos.
/// </summary>
/// <remarks>
/// Sustituye a la bandera global "ForzarEnvio" del código anterior. Ahora, cuando un teléfono se
/// conecta, recibe directamente una "foto" (snapshot) de todos los estados conocidos.
/// </remarks>
internal sealed class StateHub : IStatePublisher
{
    private readonly ConnectionManager _connections;
    private readonly Dictionary<string, StateMessage> _latestByTopic = new(StringComparer.Ordinal);

    // Un único candado protege el diccionario Y el orden de envío (ver AttachClient).
    // "Lock" es el tipo de candado moderno de .NET; equivale a un std::mutex usado con lock_guard.
    private readonly Lock _sync = new();

    public StateHub(ConnectionManager connections)
    {
        _connections = connections;
    }

    public void Publish(string topic, object data)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(topic);
        ArgumentNullException.ThrowIfNull(data);

        // Se serializa FUERA del candado: es la parte más costosa y no necesita protección.
        JsonElement element = JsonSerializer.SerializeToElement(data, ProtocolJson.Options);
        var message = new StateMessage(topic, element);

        lock (_sync)
        {
            // Si el JSON es idéntico al anterior no se reenvía: ahorra red y batería del teléfono.
            if (_latestByTopic.TryGetValue(topic, out StateMessage? previous)
                && JsonElement.DeepEquals(previous.Data, element))
            {
                return;
            }

            _latestByTopic[topic] = message;
            _connections.Broadcast(ProtocolJson.Serialize(message));
        }
    }

    /// <summary>
    /// Registra un cliente nuevo y le envía todos los estados conocidos.
    /// </summary>
    /// <remarks>
    /// Se hace dentro del mismo candado que <see cref="Publish"/> para evitar una condición de
    /// carrera: sin él, un estado nuevo podría publicarse entre "leer la foto" y "registrar al
    /// cliente", y el cliente acabaría viendo un valor viejo después de uno nuevo.
    /// </remarks>
    public void AttachClient(ClientConnection client)
    {
        lock (_sync)
        {
            foreach (StateMessage state in _latestByTopic.Values)
            {
                client.Send(state);
            }

            _connections.Add(client);
        }
    }

    public void DetachClient(ClientConnection client) => _connections.Remove(client);

    /// <summary>Copia de los estados actuales (útil para diagnóstico y tests).</summary>
    public IReadOnlyList<StateMessage> GetSnapshot()
    {
        lock (_sync)
        {
            return [.. _latestByTopic.Values];
        }
    }
}
