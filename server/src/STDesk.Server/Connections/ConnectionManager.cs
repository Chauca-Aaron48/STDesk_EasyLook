using System.Collections.Concurrent;

namespace STDesk.Server.Connections;

/// <summary>Registro de los teléfonos conectados.</summary>
/// <remarks>
/// <see cref="ConcurrentDictionary{TKey,TValue}"/> es seguro para usar desde varios hilos sin
/// <c>lock</c> explícito: cada teléfono se atiende en su propio flujo asíncrono y pueden
/// conectarse o desconectarse a la vez.
/// </remarks>
internal sealed class ConnectionManager
{
    private readonly ConcurrentDictionary<Guid, ClientConnection> _clients = new();

    public int Count => _clients.Count;

    public void Add(ClientConnection client) => _clients[client.Id] = client;

    public void Remove(ClientConnection client) => _clients.TryRemove(client.Id, out _);

    /// <summary>Encola el mismo mensaje (ya serializado) en todos los clientes.</summary>
    public void Broadcast(byte[] utf8Json)
    {
        foreach (ClientConnection client in _clients.Values)
        {
            client.Enqueue(utf8Json);
        }
    }
}
