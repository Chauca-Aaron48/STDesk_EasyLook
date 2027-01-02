using System.Net;
using QRCoder;

namespace STDesk.Server.Security;

/// <summary>
/// Enlace que lleva el QR: todo lo que el móvil necesita para emparejarse sin escribir nada.
/// </summary>
/// <remarks>
/// <c>stdesk://pair?v=1&amp;h=192.168.1.20,10.0.0.5&amp;p=8765&amp;c=CÓDIGO&amp;fp=HUELLA</c>
/// <list type="bullet">
/// <item><c>h</c>: IPs del PC en la red local; el móvil prueba cada una.</item>
/// <item><c>c</c>: código de un solo uso (<see cref="PairingSession"/>).</item>
/// <item><c>fp</c>: huella del certificado (<see cref="CertificateStore.FingerprintOf"/>).</item>
/// </list>
/// El código y la huella están en Base64 URL, así que no hace falta escaparlos.
/// </remarks>
internal static class PairingLink
{
    public const int Version = 1;

    public static string Build(IEnumerable<IPAddress> hosts, int port, string code, string fingerprint) =>
        $"stdesk://pair?v={Version}&h={string.Join(',', hosts)}&p={port}&c={code}&fp={fingerprint}";

    /// <summary>
    /// QR como imagen PNG para la ventana de emparejamiento: módulos azul oscuro (el de la app)
    /// sobre blanco, con su margen, para que cualquier escáner lo lea.
    /// </summary>
    public static byte[] RenderQrPng(string link)
    {
        using var generator = new QRCodeGenerator();
        using QRCodeData data = generator.CreateQrCode(link, QRCodeGenerator.ECCLevel.L);
        using var qr = new PngByteQRCode(data);
        return qr.GetGraphic(12, [0x13, 0x2C, 0x5B, 0xFF], [0xFF, 0xFF, 0xFF, 0xFF], drawQuietZones: true);
    }

    /// <summary>
    /// QR en texto para la consola, si no se puede abrir la ventana: cada carácter (▀ ▄ █) pinta
    /// dos filas de módulos. Los bloques son los módulos claros, pensado para el fondo oscuro
    /// habitual de la consola.
    /// </summary>
    public static string RenderQr(string link)
    {
        using var generator = new QRCodeGenerator();
        using QRCodeData data = generator.CreateQrCode(link, QRCodeGenerator.ECCLevel.L);
        using var qr = new AsciiQRCode(data);
        return qr.GetGraphicSmall(drawQuietZones: true, invert: false);
    }
}
