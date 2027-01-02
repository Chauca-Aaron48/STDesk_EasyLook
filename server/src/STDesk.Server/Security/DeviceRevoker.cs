namespace STDesk.Server.Security;

/// <summary>
/// Quita el acceso a un móvil: borra su token y corta al momento sus conexiones abiertas, sin
/// tocar los demás móviles. Es lo que usarán <c>--olvidar-dispositivo</c> y el panel.
/// </summary>
/// <remarks>
/// El orden importa: primero se borra el token y después se cortan las conexiones. Una petición
/// que se autentique justo entre medias la para <see cref="DeviceAuthenticationMiddleware"/>,
/// que vuelve a comprobar el móvil después de apuntarse en <see cref="DeviceConnections"/>.
/// </remarks>
internal sealed class DeviceRevoker
{
    private readonly PairedDeviceStore _devices;
    private readonly DeviceConnections _connections;

    public DeviceRevoker(PairedDeviceStore devices, DeviceConnections connections)
    {
        _devices = devices;
        _connections = connections;
    }

    /// <summary>
    /// Revoca <paramref name="deviceId"/>. Devuelve false si no estaba emparejado; las conexiones
    /// que tuviera abiertas se cortan igualmente.
    /// </summary>
    public bool Revoke(string deviceId)
    {
        bool removed = _devices.Remove(deviceId);
        _connections.AbortAll(deviceId);
        return removed;
    }

    /// <summary>Revoca todos los móviles (<c>--olvidar-dispositivos</c>).</summary>
    public void RevokeAll()
    {
        _devices.Clear();
        _connections.AbortEveryone();
    }
}
