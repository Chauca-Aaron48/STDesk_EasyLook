using System.Buffers.Text;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

namespace STDesk.Server.Security;

/// <summary>
/// Certificado propio del servidor para cifrar la conexión (<c>wss://</c>, <c>https://</c>).
/// </summary>
/// <remarks>
/// Se crea la primera vez y se reutiliza siempre: su huella va en el QR y el móvil la guarda
/// para comprobar que habla con este PC y no con otro (<i>certificate pinning</i>). Si cambiara,
/// los móviles emparejados dejarían de conectarse. Como no lo firma ninguna autoridad, la
/// seguridad depende de esa huella y no del nombre o la IP del servidor.
/// </remarks>
internal sealed class CertificateStore
{
    /// <summary>Años de validez: de sobra para no tener que volver a emparejar por caducidad.</summary>
    public const int ValidityYears = 10;

    private static readonly byte[] Entropy = "STDesk.Certificate"u8.ToArray();

    private readonly string _path;

    public CertificateStore(string path)
    {
        _path = path;
    }

    /// <summary>Archivo por defecto: <c>%LOCALAPPDATA%\STDesk\certificate.bin</c>.</summary>
    public static string DefaultPath => Path.Combine(ProtectedFile.DataDirectory, "certificate.bin");

    public X509Certificate2 LoadOrCreate()
    {
        byte[]? pfx = ProtectedFile.TryRead(_path, Entropy);
        if (pfx is not null && TryLoad(pfx) is { } existing)
        {
            if (existing.NotAfter > DateTime.Now)
            {
                return existing;
            }

            existing.Dispose();
        }

        pfx = CreatePfx();
        ProtectedFile.Write(_path, pfx, Entropy);

        // Se carga desde el PFX también al crearlo: en Windows, TLS (Schannel) no acepta la
        // clave "efímera" que deja CreateSelfSigned; al cargar el PFX queda una clave utilizable.
        return TryLoad(pfx) ?? throw new CryptographicException("The new server certificate could not be loaded.");
    }

    /// <summary>
    /// Huella SHA-256 del certificado completo (DER) en Base64 URL sin relleno: 43 caracteres
    /// que caben en el QR. El móvil calcula lo mismo sobre el certificado que recibe.
    /// </summary>
    public static string FingerprintOf(X509Certificate2 certificate) =>
        Base64Url.EncodeToString(SHA256.HashData(certificate.RawData));

    private static byte[] CreatePfx()
    {
        using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var request = new CertificateRequest("CN=STDesk", key, HashAlgorithmName.SHA256);
        request.CertificateExtensions.Add(new X509BasicConstraintsExtension(false, false, 0, true));
        request.CertificateExtensions.Add(new X509KeyUsageExtension(X509KeyUsageFlags.DigitalSignature, true));
        request.CertificateExtensions.Add(new X509EnhancedKeyUsageExtension(
            [new Oid("1.3.6.1.5.5.7.3.1", "Server Authentication")], false));

        DateTimeOffset now = DateTimeOffset.UtcNow;
        using X509Certificate2 certificate = request.CreateSelfSigned(now.AddDays(-1), now.AddYears(ValidityYears));
        return certificate.Export(X509ContentType.Pfx);
    }

    private static X509Certificate2? TryLoad(byte[] pfx)
    {
        try
        {
            return X509CertificateLoader.LoadPkcs12(pfx, password: null);
        }
        catch (CryptographicException)
        {
            return null;
        }
    }
}
