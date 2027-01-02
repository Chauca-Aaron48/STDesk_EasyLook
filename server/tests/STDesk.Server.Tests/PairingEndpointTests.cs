using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.Extensions.Logging.Abstractions;
using STDesk.Server.Security;

namespace STDesk.Server.Tests;

public sealed class PairingEndpointTests : IDisposable
{
    private readonly TemporaryDirectory _directory = new();
    private readonly ManualTimeProvider _time = new();
    private readonly PairingSession _session;
    private readonly PairedDeviceStore _devices;
    private readonly PairingEndpoint _endpoint;

    public PairingEndpointTests()
    {
        _session = new PairingSession(_time);
        _devices = new PairedDeviceStore(_directory.File("devices.bin"), _time);
        _endpoint = new PairingEndpoint(_session, _devices, NullLogger<PairingEndpoint>.Instance);
    }

    public void Dispose() => _directory.Dispose();

    [Fact]
    public async Task ValidCode_PairsTheDeviceAndReturnsAWorkingToken()
    {
        string code = _session.Start();

        IResult result = _endpoint.Handle(new PairRequest(code, "Pixel 8"), "192.168.1.20");

        PairResponse response = Assert.IsType<Ok<PairResponse>>(result).Value!;
        Assert.Equal("Pixel 8", _devices.Authenticate(response.Token)?.Name);
        Assert.True(_session.Paired.IsCompletedSuccessfully);
        Assert.Equal("Pixel 8", await _session.Paired);
    }

    [Fact]
    public void SameCodeTwice_SecondAttemptIsForbidden()
    {
        string code = _session.Start();
        _endpoint.Handle(new PairRequest(code, "Pixel 8"), "192.168.1.20");

        IResult second = _endpoint.Handle(new PairRequest(code, "Intruso"), "192.168.1.66");

        Assert.Equal(StatusCodes.Status403Forbidden, StatusOf(second));
        Assert.Equal(1, _devices.Count);
    }

    [Fact]
    public void WrongCode_IsForbidden()
    {
        _session.Start();

        IResult result = _endpoint.Handle(new PairRequest("codigo-falso", "Intruso"), "192.168.1.66");

        Assert.Equal(StatusCodes.Status403Forbidden, StatusOf(result));
        Assert.Equal(0, _devices.Count);
    }

    [Fact]
    public void OutsidePairingMode_IsForbidden()
    {
        IResult result = _endpoint.Handle(new PairRequest("lo-que-sea", "Pixel 8"), "192.168.1.20");

        Assert.Equal(StatusCodes.Status403Forbidden, StatusOf(result));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void MissingCode_IsBadRequest(string? code)
    {
        IResult result = _endpoint.Handle(new PairRequest(code, "Pixel 8"), "192.168.1.20");

        Assert.Equal(StatusCodes.Status400BadRequest, StatusOf(result));
    }

    [Theory]
    [InlineData("Pixel 8", "Pixel 8")]
    [InlineData("  Pixel\r\n8  ", "Pixel8")]
    [InlineData(null, "Android")]
    [InlineData("   ", "Android")]
    public void CleanName_RemovesControlCharactersAndFallsBack(string? name, string expected)
    {
        Assert.Equal(expected, PairingEndpoint.CleanName(name));
    }

    [Fact]
    public void CleanName_TruncatesLongNames()
    {
        Assert.Equal(PairingEndpoint.MaxDeviceNameLength, PairingEndpoint.CleanName(new string('a', 500)).Length);
    }

    private static int? StatusOf(IResult result) => (result as IStatusCodeHttpResult)?.StatusCode;
}
