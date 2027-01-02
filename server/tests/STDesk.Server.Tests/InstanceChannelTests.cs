using System.IO.Pipes;
using System.Text;
using Microsoft.Extensions.Logging.Abstractions;
using STDesk.Server.Hosting;
using STDesk.Server.Security;
using STDesk.Server.Ui;

namespace STDesk.Server.Tests;

/// <summary>
/// Una segunda copia de STDesk le pasa su orden a la que está en marcha. Lo importante: olvidar un
/// móvil desde otra terminal se aplica al servidor activo (memoria, archivo y conexiones).
/// </summary>
public sealed class InstanceChannelTests : IAsyncLifetime, IDisposable
{
    private readonly TemporaryDirectory _directory = new();
    private readonly string _pipeName = "STDesk.Tests." + Guid.NewGuid().ToString("N");
    private readonly PairedDeviceStore _devices;
    private readonly DeviceConnections _connections = new();
    private readonly FakePairingTrigger _pairing = new();
    private readonly FakeNotifier _notifier = new();
    private readonly InstanceCommandHandler _handler;
    private readonly InstanceServer _server;

    public InstanceChannelTests()
    {
        _devices = new PairedDeviceStore(_directory.File("devices.bin"), new ManualTimeProvider());
        _handler = new InstanceCommandHandler(_devices, new DeviceRevoker(_devices, _connections), _pairing, _notifier);
        _server = new InstanceServer(_pipeName, _handler, NullLogger<InstanceServer>.Instance);
    }

    public Task InitializeAsync() => _server.StartAsync(CancellationToken.None);

    public Task DisposeAsync() => _server.StopAsync(CancellationToken.None);

    public void Dispose()
    {
        _server.Dispose();
        _directory.Dispose();
    }

    // ── Por el canal real ───────────────────────────────────────────────────

    [Fact]
    public async Task ForgetDevice_FromAnotherProcess_RevokesItInTheRunningServerAndClosesItsConnections()
    {
        (PairedDevice pixel, string pixelToken) = _devices.Add("Pixel 8");
        (_, string tabletToken) = _devices.Add("Tablet");
        bool aborted = false;
        _connections.Register(pixel.Id, () => aborted = true);

        (int exitCode, string output) = await ForwardAsync("--olvidar-dispositivo", "pixel 8");

        Assert.Equal(0, exitCode);
        Assert.Contains("Forgot Pixel 8", output, StringComparison.Ordinal);
        Assert.Null(_devices.Authenticate(pixelToken)); // el servidor activo ya no lo acepta
        Assert.NotNull(_devices.Authenticate(tabletToken));
        Assert.True(aborted);

        // Y no vuelve: el archivo tampoco lo tiene.
        var reloaded = new PairedDeviceStore(_directory.File("devices.bin"), new ManualTimeProvider());
        Assert.Null(reloaded.Authenticate(pixelToken));
    }

    [Fact]
    public async Task ListDevices_FromAnotherProcess_ShowsTheRunningServersList()
    {
        _devices.Add("Pixel 8");

        (int exitCode, string output) = await ForwardAsync("--dispositivos");

        Assert.Equal(0, exitCode);
        Assert.Contains("Pixel 8", output, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ForgetUnknownDevice_FromAnotherProcess_FailsWithExitCode1()
    {
        _devices.Add("Pixel 8");

        (int exitCode, _) = await ForwardAsync("--olvidar-dispositivo", "iPhone");

        Assert.Equal(1, exitCode);
        Assert.Equal(1, _devices.Count);
    }

    [Fact]
    public async Task OpeningAgain_ShowsANotificationInTheRunningServer()
    {
        (int exitCode, string output) = await ForwardAsync();

        Assert.Equal(0, exitCode);
        Assert.Single(_notifier.Titles);
        Assert.Contains("already running", output, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AMessageThatIsNotJson_IsIgnored_AndTheNextOneIsStillServed()
    {
        await using (var pipe = new NamedPipeClientStream(".", _pipeName, PipeDirection.InOut, PipeOptions.CurrentUserOnly))
        {
            await pipe.ConnectAsync(5000);
            await pipe.WriteAsync(Encoding.UTF8.GetBytes("esto no es json\n"));
        }

        (int exitCode, _) = await ForwardAsync("--emparejar");

        Assert.Equal(0, exitCode);
        Assert.Equal(1, _pairing.Requests);
    }

    [Fact]
    public void NobodyListening_FailsWithAClearMessage()
    {
        var error = new StringWriter();

        int exitCode = RunningInstance.Forward(
            StartupArguments.Parse([]),
            "STDesk.Tests.nadie." + Guid.NewGuid().ToString("N"),
            new StringWriter(),
            error,
            TimeSpan.FromMilliseconds(200));

        Assert.Equal(1, exitCode);
        Assert.Contains("did not answer", error.ToString(), StringComparison.Ordinal);
    }

    // ── Lógica del servidor en marcha ───────────────────────────────────────

    [Fact]
    public void Pair_OpensThePairingWindow()
    {
        InstanceResponse response = _handler.Handle(InstanceRequest.From(StartupArguments.Parse(["--emparejar"])));

        Assert.Equal(0, response.ExitCode);
        Assert.Equal(1, _pairing.Requests);
        Assert.Empty(_notifier.Titles); // pide algo concreto: no es "abrir otra vez"
    }

    [Fact]
    public void ForgetAllDevices_ClosesEveryConnection()
    {
        (PairedDevice pixel, _) = _devices.Add("Pixel 8");
        int aborts = 0;
        _connections.Register(pixel.Id, () => aborts++);

        InstanceResponse response = _handler.Handle(InstanceRequest.From(StartupArguments.Parse(["--olvidar-dispositivos"])));

        Assert.Equal(0, response.ExitCode);
        Assert.Equal(0, _devices.Count);
        Assert.Equal(1, aborts);
    }

    [Fact]
    public void Describe_SummarisesTheRequestForTheLog()
    {
        Assert.Equal("open", InstanceRequest.From(StartupArguments.Parse([])).Describe());
        Assert.Equal(
            "--olvidar-dispositivo \"Pixel 8\" --emparejar",
            InstanceRequest.From(StartupArguments.Parse(["--emparejar", "--olvidar-dispositivo", "Pixel 8"])).Describe());
    }

    /// <summary>Como una segunda copia lanzada con <paramref name="args"/>: envía por el canal y devuelve lo que enseñaría.</summary>
    private async Task<(int ExitCode, string Output)> ForwardAsync(params string[] args)
    {
        var output = new StringWriter();
        var error = new StringWriter();

        // Forward es síncrono (así lo usa Program.cs); aquí va a otro hilo para no bloquear el servidor de prueba.
        int exitCode = await Task.Run(() => RunningInstance.Forward(StartupArguments.Parse(args), _pipeName, output, error));

        Assert.Equal(string.Empty, error.ToString());
        return (exitCode, output.ToString());
    }

    private sealed class FakePairingTrigger : IPairingTrigger
    {
        public int Requests { get; private set; }

        public void RequestPairing() => Requests++;
    }

    private sealed class FakeNotifier : IUserNotifier
    {
        public List<string> Titles { get; } = [];

        public void Notify(string title, string text) => Titles.Add(title);
    }
}
