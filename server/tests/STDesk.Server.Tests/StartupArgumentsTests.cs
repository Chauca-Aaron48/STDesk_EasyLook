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
        Assert.False(parsed.ListDevices);
        Assert.Null(parsed.ForgetDevice);
        Assert.Null(parsed.Error);
        Assert.Empty(parsed.Remaining);
    }

    [Fact]
    public void Parse_ForgetDevice_TakesTheNextArgumentAsTheDevice()
    {
        StartupArguments parsed = StartupArguments.Parse(["--olvidar-dispositivo", "Pixel 8", "--urls", "http://x"]);

        Assert.Equal("Pixel 8", parsed.ForgetDevice);
        Assert.Null(parsed.Error);
        Assert.Equal(["--urls", "http://x"], parsed.Remaining);
    }

    [Theory]
    [InlineData("--olvidar-dispositivo")]
    [InlineData("--olvidar-dispositivo", "--emparejar")]
    [InlineData("--olvidar-dispositivo", "  ")]
    public void Parse_ForgetDeviceWithoutADevice_IsAnError(params string[] args)
    {
        StartupArguments parsed = StartupArguments.Parse(args);

        Assert.Null(parsed.ForgetDevice);
        Assert.NotNull(parsed.Error);
    }

    [Fact]
    public void Parse_ListDevices()
    {
        Assert.True(StartupArguments.Parse(["--DISPOSITIVOS"]).ListDevices);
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
