using System.Net;

namespace STDesk.Server.Security;

/// <summary>IP del cliente en forma legible para los logs.</summary>
internal static class RemoteAddress
{
    public static string Of(HttpContext context) => Format(context.Connection.RemoteIpAddress);

    /// <summary>
    /// El servidor escucha en IPv4 e IPv6 a la vez, así que las IPv4 llegan "disfrazadas" de IPv6
    /// (::ffff:192.168.1.5). Se convierten a su forma normal para que el log sea legible.
    /// </summary>
    public static string Format(IPAddress? address)
    {
        if (address is null)
        {
            return "unknown";
        }

        return address.IsIPv4MappedToIPv6 ? address.MapToIPv4().ToString() : address.ToString();
    }
}
