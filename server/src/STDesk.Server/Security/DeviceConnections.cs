namespace STDesk.Server.Security;

/// <summary>
/// Peticiones abiertas de cada móvil (el WebSocket, el vídeo o una carátula a medio descargar),
/// para poder cortarlas al revocarlo. Las apunta <see cref="DeviceAuthenticationMiddleware"/>:
/// así cualquier endpoint, también uno nuevo, queda cubierto sin hacer nada.
/// </summary>
/// <remarks>
/// El token solo se comprueba al abrir la conexión: sin esto, un WebSocket ya abierto seguiría
/// funcionando después de olvidar el móvil.
/// </remarks>
internal sealed class DeviceConnections
{
    private readonly Lock _lock = new();
    private readonly Dictionary<string, List<Action>> _aborts = [];

    /// <summary>
    /// Apunta una petición de <paramref name="deviceId"/>; <paramref name="abort"/> la corta.
    /// Se quita del registro al liberar lo que devuelve (cuando la petición termina).
    /// </summary>
    public IDisposable Register(string deviceId, Action abort)
    {
        lock (_lock)
        {
            if (!_aborts.TryGetValue(deviceId, out List<Action>? list))
            {
                list = [];
                _aborts[deviceId] = list;
            }

            list.Add(abort);
        }

        return new Registration(this, deviceId, abort);
    }

    /// <summary>Peticiones abiertas de <paramref name="deviceId"/>.</summary>
    public int CountOf(string deviceId)
    {
        lock (_lock)
        {
            return _aborts.TryGetValue(deviceId, out List<Action>? list) ? list.Count : 0;
        }
    }

    /// <summary>Corta todas las peticiones abiertas de <paramref name="deviceId"/> y devuelve cuántas eran.</summary>
    public int AbortAll(string deviceId)
    {
        List<Action> aborts;
        lock (_lock)
        {
            if (!_aborts.Remove(deviceId, out List<Action>? list))
            {
                return 0;
            }

            aborts = list;
        }

        // Fuera del lock: cortar una conexión hace que su petición termine y se desregistre.
        foreach (Action abort in aborts)
        {
            abort();
        }

        return aborts.Count;
    }

    /// <summary>Corta las peticiones abiertas de todos los móviles.</summary>
    public int AbortEveryone()
    {
        string[] deviceIds;
        lock (_lock)
        {
            deviceIds = [.. _aborts.Keys];
        }

        return deviceIds.Sum(AbortAll);
    }

    private void Unregister(string deviceId, Action abort)
    {
        lock (_lock)
        {
            if (_aborts.TryGetValue(deviceId, out List<Action>? list) && list.Remove(abort) && list.Count == 0)
            {
                _aborts.Remove(deviceId);
            }
        }
    }

    private sealed class Registration(DeviceConnections owner, string deviceId, Action abort) : IDisposable
    {
        private int _disposed;

        public void Dispose()
        {
            if (Interlocked.Exchange(ref _disposed, 1) == 0)
            {
                owner.Unregister(deviceId, abort);
            }
        }
    }
}
