using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging.Abstractions;
using STDesk.Server.Security;

namespace STDesk.Server.Tests;

public sealed class DeviceAuthenticationMiddlewareTests : IDisposable
{
    private readonly TemporaryDirectory _directory = new();
    private readonly PairedDeviceStore _devices;
    private bool _nextCalled;

    public DeviceAuthenticationMiddlewareTests()
    {
        _devices = new PairedDeviceStore(_directory.File("devices.bin"), new ManualTimeProvider());
    }

    public void Dispose() => _directory.Dispose();

    [Theory]
    [InlineData("/ws")]
    [InlineData("/video/pip")]
    [InlineData("/assets/abc")]
    public async Task WithoutToken_Returns401AndStops(string path)
    {
        HttpContext context = NewContext(path);

        await NewMiddleware().InvokeAsync(context);

        Assert.Equal(StatusCodes.Status401Unauthorized, context.Response.StatusCode);
        Assert.False(_nextCalled);
    }

    [Fact]
    public async Task WithUnknownToken_Returns401()
    {
        _devices.Add("Pixel 8");
        HttpContext context = NewContext("/ws", "Bearer token-falso");

        await NewMiddleware().InvokeAsync(context);

        Assert.Equal(StatusCodes.Status401Unauthorized, context.Response.StatusCode);
        Assert.False(_nextCalled);
    }

    [Fact]
    public async Task WithTokenWithoutBearerPrefix_Returns401()
    {
        (_, string token) = _devices.Add("Pixel 8");
        HttpContext context = NewContext("/ws", token);

        await NewMiddleware().InvokeAsync(context);

        Assert.False(_nextCalled);
    }

    [Fact]
    public async Task WithValidToken_PassesAndRemembersTheDevice()
    {
        (PairedDevice device, string token) = _devices.Add("Pixel 8");
        HttpContext context = NewContext("/ws", "Bearer " + token);

        await NewMiddleware().InvokeAsync(context);

        Assert.True(_nextCalled);
        Assert.Equal(device, DeviceAuthenticationMiddleware.DeviceOf(context));
    }

    [Theory]
    [InlineData("/")]
    [InlineData("/pair")]
    [InlineData("/PAIR")]
    public async Task PublicRoutes_PassWithoutToken(string path)
    {
        HttpContext context = NewContext(path);

        await NewMiddleware().InvokeAsync(context);

        Assert.True(_nextCalled);
        Assert.Null(DeviceAuthenticationMiddleware.DeviceOf(context));
    }

    private DeviceAuthenticationMiddleware NewMiddleware() => new(
        _ =>
        {
            _nextCalled = true;
            return Task.CompletedTask;
        },
        _devices,
        NullLogger<DeviceAuthenticationMiddleware>.Instance);

    private static DefaultHttpContext NewContext(string path, string? authorization = null)
    {
        var context = new DefaultHttpContext();
        context.Request.Path = path;
        if (authorization is not null)
        {
            context.Request.Headers.Authorization = authorization;
        }

        return context;
    }
}
