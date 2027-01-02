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
/// Modo de emparejamiento: si no hay ningún móvil emparejado (o se arrancó con
/// <c>--emparejar</c>), abre la ventana con el QR (<see cref="PairingWindow"/>); si no se puede,
/// lo muestra en la consola. Cada código dura <see cref="PairingSession.Lifetime"/>; al caducar
/// se muestra otro, hasta que un móvil lo usa o se cierra la ventana.
/// </summary>
internal sealed class PairingService : BackgroundService
{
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

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        // Se espera a que el servidor esté escuchando: así el QR sale después del resto del arranque.
        await WaitForStartAsync(stoppingToken);

        if (_devices.Count > 0 && !_options.ForcePairing)
        {
            _logger.PairedDevicesSummary(_devices.Count, StartupArguments.PairFlag);
            return;
        }

        PairingWindow? window = await TryOpenWindowAsync(stoppingToken);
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
