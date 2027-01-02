using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.Extensions.Logging.Abstractions;
using STDesk.Server.Security;

namespace STDesk.Server.Tests;

public sealed class DeviceAuthenticationMiddlewareTests : IDisposable
{
    private readonly TemporaryDirectory _directory = new();
    private readonly PairedDeviceStore _devices;
    private readonly DeviceConnections _connections = new();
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

    [Fact]
    public async Task AnOpenRequest_IsRegisteredWhileItRuns_AndUnregisteredAfterwards()
    {
        (PairedDevice device, string token) = _devices.Add("Pixel 8");
        int countDuringRequest = -1;
        DeviceAuthenticationMiddleware middleware = NewMiddleware(_ =>
        {
            countDuringRequest = _connections.CountOf(device.Id);
            return Task.CompletedTask;
        });

        await middleware.InvokeAsync(NewContext("/ws", "Bearer " + token));

        Assert.Equal(1, countDuringRequest);
        Assert.Equal(0, _connections.CountOf(device.Id));
    }

    [Fact]
    public async Task RevokingADevice_AbortsItsOpenConnections_AndLeavesTheOthersOpen()
    {
        (PairedDevice pixel, string pixelToken) = _devices.Add("Pixel 8");
        (PairedDevice tablet, string tabletToken) = _devices.Add("Tablet");
        var release = new TaskCompletionSource();
        DeviceAuthenticationMiddleware middleware = NewMiddleware(_ => release.Task);

        // Dos WebSocket abiertos a la vez, uno de cada móvil.
        (DefaultHttpContext pixelContext, AbortRecorder pixelAbort) = NewAbortableContext("/ws", pixelToken);
        (DefaultHttpContext tabletContext, AbortRecorder tabletAbort) = NewAbortableContext("/ws", tabletToken);
        Task pixelRequest = middleware.InvokeAsync(pixelContext);
        Task tabletRequest = middleware.InvokeAsync(tabletContext);

        bool removed = new DeviceRevoker(_devices, _connections).Revoke(pixel.Id);

        Assert.True(removed);
        Assert.True(pixelAbort.Aborted);
        Assert.False(tabletAbort.Aborted);
        Assert.Equal(1, _connections.CountOf(tablet.Id));
        Assert.Null(_devices.Authenticate(pixelToken));
        Assert.Equal(tablet, _devices.Authenticate(tabletToken));

        release.SetResult();
        await Task.WhenAll(pixelRequest, tabletRequest);
    }

    [Fact]
    public async Task AfterRevoking_TheTokenOfThatDeviceIsRejected()
    {
        (PairedDevice device, string token) = _devices.Add("Pixel 8");
        new DeviceRevoker(_devices, _connections).Revoke(device.Id);
        HttpContext context = NewContext("/ws", "Bearer " + token);

        await NewMiddleware().InvokeAsync(context);

        Assert.Equal(StatusCodes.Status401Unauthorized, context.Response.StatusCode);
        Assert.False(_nextCalled);
    }

    private DeviceAuthenticationMiddleware NewMiddleware() => NewMiddleware(_ =>
    {
        _nextCalled = true;
        return Task.CompletedTask;
    });

    private DeviceAuthenticationMiddleware NewMiddleware(RequestDelegate next) =>
        new(next, _devices, _connections, NullLogger<DeviceAuthenticationMiddleware>.Instance);

    private static (DefaultHttpContext Context, AbortRecorder Abort) NewAbortableContext(string path, string token)
    {
        DefaultHttpContext context = NewContext(path, "Bearer " + token);
        var abort = new AbortRecorder();
        context.Features.Set<IHttpRequestLifetimeFeature>(abort);
        return (context, abort);
    }

    /// <summary>Apunta si se cortó la conexión (en el servidor real, Kestrel la cierra).</summary>
    private sealed class AbortRecorder : IHttpRequestLifetimeFeature
    {
        public bool Aborted { get; private set; }

        public CancellationToken RequestAborted { get; set; }

        public void Abort() => Aborted = true;
    }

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
