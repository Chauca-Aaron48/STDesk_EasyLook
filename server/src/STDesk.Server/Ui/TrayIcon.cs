using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using STDesk.Server.Hosting;
using STDesk.Server.Logging;
using STDesk.Server.Security;

namespace STDesk.Server.Ui;

/// <summary>
/// Icono de STDesk junto al reloj: muestra que el servidor sigue en marcha sin consola y da acceso
/// a lo básico. Menú: Emparejar móvil · Iniciar con Windows · Abrir carpeta de registros · Salir.
/// </summary>
/// <remarks>
/// Como la ventana del QR, vive en un hilo propio con su bucle de mensajes (STA). Si no se puede
/// crear (p. ej. sin escritorio), el servidor sigue funcionando igual, solo que sin icono.
/// </remarks>
internal sealed class TrayIcon : IHostedService, IUserNotifier
{
    /// <summary>Azul de la ventana del QR (#132C5B), para que el icono se reconozca.</summary>
    private static readonly Color Brand = Color.FromArgb(0x13, 0x2C, 0x5B);

    private static readonly TimeSpan StartTimeout = TimeSpan.FromSeconds(10);
    private const int BalloonMilliseconds = 5000;

    private readonly IPairingTrigger _pairing;
    private readonly StartupRegistration _startup;
    private readonly PairedDeviceStore _devices;
    private readonly IHostApplicationLifetime _lifetime;
    private readonly ILogger<TrayIcon> _logger;
    private readonly string _logDirectory;
    private readonly TaskCompletionSource _ready = new(TaskCreationOptions.RunContinuationsAsynchronously);

    private ApplicationContext? _context;
    private NotifyIcon? _icon;

    /// <summary>Control sin ventana del hilo del icono: por él se le pasa trabajo desde otros hilos.</summary>
    private Control? _uiThread;

    public TrayIcon(
        IPairingTrigger pairing,
        StartupRegistration startup,
        PairedDeviceStore devices,
        IHostApplicationLifetime lifetime,
        ILogger<TrayIcon> logger,
        string logDirectory)
    {
        _pairing = pairing;
        _startup = startup;
        _devices = devices;
        _lifetime = lifetime;
        _logger = logger;
        _logDirectory = logDirectory;
    }

    /// <summary>"2 móviles emparejados", para la primera línea del menú.</summary>
    public static string DescribeDevices(int count) => count switch
    {
        0 => "Ningún móvil emparejado",
        1 => "1 móvil emparejado",
        _ => $"{count} móviles emparejados",
    };

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        var thread = new Thread(Run) { IsBackground = true, Name = "STDesk tray icon" };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();

        try
        {
            await _ready.Task.WaitAsync(StartTimeout, cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            _logger.TrayIconUnavailable(exception.Message);
        }
    }

    public Task StopAsync(CancellationToken cancellationToken)
    {
        InvokeOnUi(() =>
        {
            // Sin esto el icono se queda dibujado junto al reloj hasta que pasa el ratón por encima.
            if (_icon is not null)
            {
                _icon.Visible = false;
            }

            _context?.ExitThread();
        });
        return Task.CompletedTask;
    }

    public void Notify(string title, string text) =>
        InvokeOnUi(() => _icon?.ShowBalloonTip(BalloonMilliseconds, title, text, ToolTipIcon.Info));

    private void Run()
    {
        try
        {
            WinFormsSetup.EnsureConfigured();

            using var uiThread = new Control();
            _ = uiThread.Handle; // crea la ventana interna en este hilo, para BeginInvoke
            _uiThread = uiThread;

            using Icon image = CreateIcon(SystemInformation.SmallIconSize.Width);
            using ContextMenuStrip menu = CreateMenu();
            using var icon = new NotifyIcon { Icon = image, Text = "STDesk", ContextMenuStrip = menu, Visible = true };
            icon.MouseClick += (_, args) =>
            {
                if (args.Button == MouseButtons.Left)
                {
                    ShowMenu(icon);
                }
            };
            _icon = icon;

            using var context = new ApplicationContext();
            _context = context;
            _ready.TrySetResult();
            Application.Run(context);
            icon.Visible = false;
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            _ready.TrySetException(exception);
        }
        finally
        {
            _icon = null;
            _uiThread = null;
        }
    }

    private ContextMenuStrip CreateMenu()
    {
        var status = new ToolStripMenuItem { Enabled = false };
        var pair = new ToolStripMenuItem("Emparejar móvil", image: null, (_, _) => _pairing.RequestPairing());
        var startWithWindows = new ToolStripMenuItem("Iniciar con Windows")
        {
            CheckOnClick = true,
            Enabled = _startup.IsAvailable,
        };
        startWithWindows.Click += (_, _) => SetStartWithWindows(startWithWindows);
        var logs = new ToolStripMenuItem("Abrir carpeta de registros", image: null, (_, _) => OpenLogFolder());
        var exit = new ToolStripMenuItem("Salir", image: null, (_, _) =>
        {
            _logger.ExitRequestedFromTray();
            _lifetime.StopApplication();
        });

        var menu = new ContextMenuStrip();
        menu.Items.AddRange([status, new ToolStripSeparator(), pair, startWithWindows, logs, new ToolStripSeparator(), exit]);

        // Se lee al abrir el menú: así siempre está al día sin avisos entre hilos.
        menu.Opening += (_, _) =>
        {
            status.Text = DescribeDevices(_devices.Count);
            startWithWindows.Checked = _startup.IsEnabled;
        };
        return menu;
    }

    private void SetStartWithWindows(ToolStripMenuItem item)
    {
        try
        {
            _startup.SetEnabled(item.Checked);
            _logger.StartWithWindowsChanged(item.Checked ? "enabled" : "disabled");
        }
        catch (Exception exception) when (exception is UnauthorizedAccessException or IOException or System.Security.SecurityException)
        {
            item.Checked = _startup.IsEnabled;
            _icon?.ShowBalloonTip(BalloonMilliseconds, "No se pudo cambiar", exception.Message, ToolTipIcon.Warning);
        }
    }

    private void OpenLogFolder()
    {
        try
        {
            Directory.CreateDirectory(_logDirectory);
            Process.Start(new ProcessStartInfo { FileName = _logDirectory, UseShellExecute = true });
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or System.ComponentModel.Win32Exception)
        {
            _icon?.ShowBalloonTip(BalloonMilliseconds, "No se pudo abrir la carpeta", exception.Message, ToolTipIcon.Warning);
        }
    }

    /// <summary>
    /// Abre el menú también con el clic izquierdo. NotifyIcon solo lo hace con el derecho; su método
    /// interno además pone el menú en primer plano, para que se cierre al hacer clic fuera.
    /// </summary>
    private static void ShowMenu(NotifyIcon icon) =>
        typeof(NotifyIcon)
            .GetMethod("ShowContextMenu", BindingFlags.Instance | BindingFlags.NonPublic)
            ?.Invoke(icon, null);

    /// <summary>Ejecuta <paramref name="action"/> en el hilo del icono, si sigue vivo.</summary>
    private void InvokeOnUi(Action action)
    {
        Control? uiThread = _uiThread;
        if (uiThread is null || uiThread.IsDisposed || !uiThread.IsHandleCreated)
        {
            return;
        }

        try
        {
            uiThread.BeginInvoke(action);
        }
        catch (InvalidOperationException)
        {
            // El hilo del icono acaba de terminar.
        }
    }

    /// <summary>
    /// Icono provisional hasta que haya logotipo: cuadrado redondeado azul con una "S" blanca, que se
    /// ve bien con la barra de tareas clara y con la oscura.
    /// </summary>
    private static Icon CreateIcon(int size)
    {
        using var bitmap = new Bitmap(size, size);
        using (Graphics graphics = Graphics.FromImage(bitmap))
        {
            graphics.SmoothingMode = SmoothingMode.AntiAlias;
            graphics.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;

            float radius = size * 0.25f;
            using var shape = new GraphicsPath();
            shape.AddArc(0, 0, radius * 2, radius * 2, 180, 90);
            shape.AddArc(size - (radius * 2) - 1, 0, radius * 2, radius * 2, 270, 90);
            shape.AddArc(size - (radius * 2) - 1, size - (radius * 2) - 1, radius * 2, radius * 2, 0, 90);
            shape.AddArc(0, size - (radius * 2) - 1, radius * 2, radius * 2, 90, 90);
            shape.CloseFigure();
            using var background = new SolidBrush(Brand);
            graphics.FillPath(background, shape);

            using var font = new Font("Segoe UI", size * 0.62f, FontStyle.Bold, GraphicsUnit.Pixel);
            using var format = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
            graphics.DrawString("S", font, Brushes.White, new RectangleF(0, 0, size, size), format);
        }

        // GetHicon crea un icono que Windows no libera solo: se copia y se destruye el original.
        IntPtr handle = bitmap.GetHicon();
        try
        {
            using Icon temporary = Icon.FromHandle(handle);
            return (Icon)temporary.Clone();
        }
        finally
        {
            _ = DestroyIcon(handle);
        }
    }

    [DllImport("user32.dll")]
    private static extern bool DestroyIcon(IntPtr handle);
}
