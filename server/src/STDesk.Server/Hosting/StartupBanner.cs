using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using STDesk.Server.Configuration;
using STDesk.Server.Logging;

namespace STDesk.Server.Hosting;

/// <summary>Muestra al arrancar las direcciones a las que puede conectarse el teléfono.</summary>
internal static class StartupBanner
{
    public static void Print(ILogger logger, ServerOptions options)
    {
        logger.ServerListening(options.Port);

        foreach (IPAddress address in GetLanIPv4Addresses())
        {
            logger.ConnectionHint(address, options.Port, options.WebSocketPath);
        }
    }

    /// <summary>
    /// IPv4 de las tarjetas de red activas, excluyendo loopback (127.0.0.1) y túneles.
    /// Más precisa que Dns.GetHostAddresses, que incluye adaptadores desconectados.
    /// </summary>
    private static IEnumerable<IPAddress> GetLanIPv4Addresses() =>
        NetworkInterface.GetAllNetworkInterfaces()
            .Where(networkInterface =>
                networkInterface.OperationalStatus == OperationalStatus.Up
                && networkInterface.NetworkInterfaceType is not (NetworkInterfaceType.Loopback or NetworkInterfaceType.Tunnel))
            .SelectMany(networkInterface => networkInterface.GetIPProperties().UnicastAddresses)
            .Select(unicastAddress => unicastAddress.Address)
            .Where(address => address.AddressFamily == AddressFamily.InterNetwork);
}
