using System.Net;
using STDesk.Server.Hosting;
using STDesk.Server.Security;

namespace STDesk.Server.Tests;

public sealed class StartupArgumentsTests
{
    [Fact]
    public void Parse_RemovesStdeskFlagsAndKeepsTheRest()
    {
        StartupArguments parsed = StartupArguments.Parse(
            ["--emparejar", "--urls", "http://x", "--OLVIDAR-DISPOSITIVOS"]);

        Assert.True(parsed.ForcePairing);
        Assert.True(parsed.ForgetDevices);
        Assert.Equal(["--urls", "http://x"], parsed.Remaining);
    }

    [Fact]
    public void Parse_NoFlags_DefaultsToFalse()
    {
        StartupArguments parsed = StartupArguments.Parse([]);

        Assert.False(parsed.ForcePairing);
        Assert.False(parsed.ForgetDevices);
        Assert.Empty(parsed.Remaining);
    }

    [Fact]
    public void PairingLink_ContainsEverythingThePhoneNeeds()
    {
        string link = PairingLink.Build(
            [IPAddress.Parse("192.168.1.20"), IPAddress.Parse("10.0.0.5")], 8765, "CODIGO", "HUELLA");

        Assert.Equal("stdesk://pair?v=1&h=192.168.1.20,10.0.0.5&p=8765&c=CODIGO&fp=HUELLA", link);
    }

    [Fact]
    public void PairingLink_RenderQrPng_ReturnsAPngImage()
    {
        byte[] png = PairingLink.RenderQrPng("stdesk://pair?v=1");

        Assert.Equal([0x89, (byte)'P', (byte)'N', (byte)'G'], png[..4]);
    }

    [Fact]
    public void PairingLink_RenderQr_DrawsABlockGraphic()
    {
        string qr = PairingLink.RenderQr("stdesk://pair?v=1");

        Assert.Contains('█', qr);
        Assert.True(qr.Split('\n').Length > 10);
    }
}
