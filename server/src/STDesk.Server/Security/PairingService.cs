using System.Threading.Channels;
using STDesk.Server.Hosting;
using STDesk.Server.Logging;
using STDesk.Server.Ui;

namespace STDesk.Server.Security;

/// <summary>Cuándo se empareja y con qué datos se arma el QR.</summary>
/// <param name="ForcePairing">true con <c>--emparejar</c>: mostrar el QR aunque ya haya móviles.</param>
/// <param name="Port">Puerto del servidor, que va en el QR.</param>
/// <param name="Fingerprint">Huella del certificado, que va en el QR.</param>
internal sealed record PairingOptions(bool ForcePairing, int Port, string Fingerprint);

/// <summary>
/// Modo de emparejamiento: abre la ventana con el QR (<see cref="PairingWindow"/>) al arrancar si
/// no hay ningún móvil emparejado (o con <c>--emparejar</c>), y después cada vez que se pide con
/// <see cref="RequestPairing"/> (menú del icono u otra copia con <c>--emparejar</c>). Si no se
/// puede abrir la ventana, muestra el QR en la consola. Cada código dura
/// <see cref="PairingSession.Lifetime"/>; al caducar se muestra otro, hasta que un móvil lo usa o
/// se cierra la ventana.
/// </summary>
internal sealed class PairingService : BackgroundService, IPairingTrigger
{
    /// <summary>Peticiones de emparejar pendientes; varias seguidas abren una sola ventana.</summary>
    private readonly Channel<bool> _requests = Channel.CreateUnbounded<bool>();

    /// <summary>La ventana abierta ahora, para traerla al frente si se vuelve a pedir.</summary>
    private volatile PairingWindow? _window;

    private readonly PairingSession _session;
    private readonly PairedDeviceStore _devices;
    private readonly PairingOptions _options;
    private readonly IHostApplicationLifetime _lifetime;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<PairingService> _logger;

    public PairingService(
        PairingSession session,
        PairedDeviceStore devices,
        PairingOptions options,
        IHostApplicationLifetime lifetime,
        TimeProvider timeProvider,
        ILogger<PairingService> logger)
    {
        _session = session;
        _devices = devices;
        _options = options;
        _lifetime = lifetime;
        _timeProvider = timeProvider;
        _logger = logger;
    }

    public void RequestPairing()
    {
        // Ya hay una ventana: basta con enseñarla. La petición se descarta para no abrir otra al cerrarla.
        PairingWindow? window = _window;
        if (window is not null)
        {
            window.BringToFront();
            return;
        }

        _requests.Writer.TryWrite(true);
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        // Se espera a que el servidor esté escuchando: así el QR sale después del resto del arranque.
        try
        {
            await WaitForStartAsync(stoppingToken);
        }
        catch (OperationCanceledException)
        {
            return;
        }

        if (_devices.Count > 0 && !_options.ForcePairing)
        {
            _logger.PairedDevicesSummary(_devices.Count, StartupArguments.PairFlag);
        }
        else
        {
            RequestPairing();
        }

        try
        {
            await foreach (bool _ in _requests.Reader.ReadAllAsync(stoppingToken))
            {
                await PairOnceAsync(stoppingToken);

                // Lo pedido mientras la ventana estaba abierta ya se atendió con ella.
                while (_requests.Reader.TryRead(out bool _))
                {
                }
            }
        }
        catch (OperationCanceledException)
        {
            // El servidor se cierra.
        }
    }

    /// <summary>Una sesión de emparejamiento: hasta que un móvil se empareja o se cierra la ventana.</summary>
    private async Task PairOnceAsync(CancellationToken stoppingToken)
    {
        PairingWindow? window = await TryOpenWindowAsync(stoppingToken);
        _window = window;
        try
        {
            // Si el usuario cierra la ventana, se deja de emparejar: nadie está mirando el QR.
            Task closed = window?.Closed ?? Task.Delay(Timeout.Infinite, stoppingToken);

            while (!stoppingToken.IsCancellationRequested)
            {
                string code = _session.Start();
                Task<string> paired = _session.Paired;
                string link = PairingLink.Build(LanAddresses.GetIPv4(), _options.Port, code, _options.Fingerprint);
                Show(window, link);

                Task expired = Task.Delay(PairingSession.Lifetime, _timeProvider, stoppingToken);
                Task first = await Task.WhenAny(paired, expired, closed);

                if (first == paired)
                {
                    // Se deja ver el "¡Emparejado!" un momento antes de cerrar la ventana.
                    window?.ShowPaired(await paired);
                    await Task.Delay(window is null ? TimeSpan.Zero : SuccessDisplayTime, _timeProvider, stoppingToken);
                    return;
                }

                if (first == closed)
                {
                    _logger.PairingWindowClosed(StartupArguments.PairFlag);
                    return;
                }

                await expired;
                _logger.PairingCodeExpired();
            }
        }
        catch (OperationCanceledException)
        {
            // El servidor se cierra.
        }
        finally
        {
            _window = null;
            _session.Stop();
            window?.Dispose();
        }
    }

    /// <summary>Tiempo que se ve "¡Emparejado!" antes de que la ventana se cierre sola.</summary>
    private static readonly TimeSpan SuccessDisplayTime = TimeSpan.FromSeconds(3);

    /// <summary>La ventana de emparejamiento, o null si no se puede abrir (se usará la consola).</summary>
    private async Task<PairingWindow?> TryOpenWindowAsync(CancellationToken stoppingToken)
    {
        try
        {
            return await PairingWindow.OpenAsync(stoppingToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            _logger.PairingWindowUnavailable(exception.Message);
            return null;
        }
    }

    private void Show(PairingWindow? window, string link)
    {
        int minutes = (int)PairingSession.Lifetime.TotalMinutes;
        if (window is not null)
        {
            window.ShowCode(link, PairingLink.RenderQrPng(link), _session.ExpiresAt);
            _logger.PairingWindowShown(minutes);
            return;
        }

        _logger.PairingStarted(minutes);

        // Directo a la consola: el log de una línea deformaría el dibujo.
        Console.WriteLine();
        Console.WriteLine(PairingLink.RenderQr(link));
        Console.WriteLine("  No camera (emulator)? Copy this link and tap \"Pegar enlace\" in the app:");
        Console.WriteLine($"  {link}");
        Console.WriteLine();
    }

    private Task WaitForStartAsync(CancellationToken stoppingToken)
    {
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _lifetime.ApplicationStarted.Register(() => started.TrySetResult());
        return started.Task.WaitAsync(stoppingToken);
    }
}
