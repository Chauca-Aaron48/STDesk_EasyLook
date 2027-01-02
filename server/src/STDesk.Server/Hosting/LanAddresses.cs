using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;

namespace STDesk.Server.Hosting;

/// <summary>Direcciones a las que puede conectarse el teléfono.</summary>
internal static class LanAddresses
{
    /// <summary>
    /// IPv4 de las tarjetas de red activas, excluyendo loopback (127.0.0.1) y túneles.
    /// Más precisa que Dns.GetHostAddresses, que incluye adaptadores desconectados.
    /// </summary>
    public static IReadOnlyList<IPAddress> GetIPv4() =>
        [.. NetworkInterface.GetAllNetworkInterfaces()
            .Where(networkInterface =>
                networkInterface.OperationalStatus == OperationalStatus.Up
                && networkInterface.NetworkInterfaceType is not (NetworkInterfaceType.Loopback or NetworkInterfaceType.Tunnel))
            .SelectMany(networkInterface => networkInterface.GetIPProperties().UnicastAddresses)
            .Select(unicastAddress => unicastAddress.Address)
            .Where(address => address.AddressFamily == AddressFamily.InterNetwork)];
}
