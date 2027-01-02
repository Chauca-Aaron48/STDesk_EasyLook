using System.Security.Cryptography.X509Certificates;
using STDesk.Server.Security;

namespace STDesk.Server.Tests;

public sealed class CertificateStoreTests : IDisposable
{
    private readonly TemporaryDirectory _directory = new();

    public void Dispose() => _directory.Dispose();

    [Fact]
    public void LoadOrCreate_SecondTime_ReturnsTheSameCertificate()
    {
        using X509Certificate2 first = NewStore().LoadOrCreate();
        using X509Certificate2 second = NewStore().LoadOrCreate();

        Assert.Equal(CertificateStore.FingerprintOf(first), CertificateStore.FingerprintOf(second));
    }

    [Fact]
    public void LoadOrCreate_ReturnsAUsableServerCertificate()
    {
        using X509Certificate2 certificate = NewStore().LoadOrCreate();

        Assert.True(certificate.HasPrivateKey);
        Assert.True(certificate.NotAfter > DateTime.Now.AddYears(CertificateStore.ValidityYears - 1));
    }

    [Fact]
    public void LoadOrCreate_CorruptFile_CreatesANewCertificate()
    {
        Directory.CreateDirectory(_directory.Path);
        File.WriteAllBytes(_directory.File("certificate.bin"), [1, 2, 3]);

        using X509Certificate2 certificate = NewStore().LoadOrCreate();

        Assert.True(certificate.HasPrivateKey);
    }

    [Fact]
    public void FingerprintOf_IsShortBase64Url()
    {
        using X509Certificate2 certificate = NewStore().LoadOrCreate();

        string fingerprint = CertificateStore.FingerprintOf(certificate);

        // SHA-256 = 32 bytes → 43 caracteres en Base64 URL sin relleno.
        Assert.Equal(43, fingerprint.Length);
        Assert.DoesNotContain('+', fingerprint);
        Assert.DoesNotContain('/', fingerprint);
        Assert.DoesNotContain('=', fingerprint);
    }

    private CertificateStore NewStore() => new(_directory.File("certificate.bin"));
}
