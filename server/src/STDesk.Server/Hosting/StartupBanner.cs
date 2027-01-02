using System.Net;
using STDesk.Server.Configuration;
using STDesk.Server.Logging;

namespace STDesk.Server.Hosting;

/// <summary>Muestra al arrancar las direcciones a las que puede conectarse el teléfono.</summary>
internal static class StartupBanner
{
    public static void Print(ILogger logger, ServerOptions options)
    {
        logger.ServerListening(options.Port);

        foreach (IPAddress address in LanAddresses.GetIPv4())
        {
            logger.ConnectionHint(address, options.Port, options.WebSocketPath);
        }
    }
}
