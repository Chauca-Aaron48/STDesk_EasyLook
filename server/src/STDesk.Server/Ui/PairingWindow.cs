using System.Drawing;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;
using STDesk.Server.Security;

namespace STDesk.Server.Ui;

/// <summary>
/// Ventana de emparejamiento: una ventana de Windows con WebView2 (el motor de Edge) que muestra
/// la página de <c>Ui/Pairing</c> (HTML, CSS y JS). Esta clase solo abre la ventana y le pasa
/// los datos; el diseño está entero en la página.
/// </summary>
/// <remarks>
/// <para>
/// Las ventanas de Windows necesitan un hilo propio con su bucle de mensajes (STA); el servidor
/// no tiene ninguno, así que la ventana vive en un hilo aparte. Los métodos públicos se pueden
/// llamar desde cualquier hilo: reenvían el trabajo al de la ventana.
/// </para>
/// <para>
/// La página se carga desde la carpeta del programa con un nombre de host virtual
/// (<c>https://stdesk.pairing/</c>): no hay servidor web ni red de por medio, y la página no puede
/// navegar a ningún otro sitio.
/// </para>
/// </remarks>
internal sealed class PairingWindow : IDisposable
{
    private const string HostName = "stdesk.pairing";
    private const string StartUrl = $"https://{HostName}/index.html";

    /// <summary>Tamaño de la ventana en píxeles a 96 ppp; se escala con la pantalla.</summary>
    private static readonly Size LogicalClientSize = new(440, 660);

    /// <summary>El fondo de la página (#132C5B): así no hay un destello blanco al abrir.</summary>
    private static readonly Color Background = Color.FromArgb(0x13, 0x2C, 0x5B);

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private readonly TaskCompletionSource _opened = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly TaskCompletionSource _closed = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private Form? _form;
    private WebView2? _webView;

    /// <summary>El último estado enviado, para repetirlo cuando la página termina de cargar.</summary>
    private string? _lastMessage;

    private PairingWindow()
    {
    }

    /// <summary>Se completa al cerrarse la ventana, la cierre el usuario o el servidor.</summary>
    public Task Closed => _closed.Task;

    /// <summary>Carpeta de la página, copiada junto al programa al compilar.</summary>
    private static string PageFolder => Path.Combine(AppContext.BaseDirectory, "Ui", "Pairing");

    /// <summary>
    /// Abre la ventana y espera a que WebView2 esté listo. Lanza una excepción si no se puede
    /// (p. ej. falta WebView2 en Windows); el servidor muestra entonces el QR en la consola.
    /// </summary>
    public static async Task<PairingWindow> OpenAsync(CancellationToken cancellationToken)
    {
        // Lanza WebView2RuntimeNotFoundException si falta, antes de enseñar ninguna ventana.
        _ = CoreWebView2Environment.GetAvailableBrowserVersionString();

        var window = new PairingWindow();
        var thread = new Thread(window.Run) { IsBackground = true, Name = "STDesk pairing window" };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();

        try
        {
            await window._opened.Task.WaitAsync(cancellationToken);
        }
        catch
        {
            window.Dispose();
            throw;
        }

        return window;
    }

    /// <summary>Muestra un código nuevo: el QR, el enlace y la cuenta atrás hasta <paramref name="expiresAt"/>.</summary>
    public void ShowCode(string link, byte[] qrPng, DateTimeOffset expiresAt) =>
        Post(new CodeMessage(
            "code", "data:image/png;base64," + Convert.ToBase64String(qrPng), link, expiresAt.ToUnixTimeMilliseconds()));

    /// <summary>Muestra "¡Emparejado!" con el nombre del móvil.</summary>
    public void ShowPaired(string deviceName) => Post(new PairedMessage("paired", deviceName));

    /// <summary>
    /// Trae la ventana al frente (se pidió emparejar con ella ya abierta). Si Windows no deja
    /// quitarle el foco a otra aplicación, al menos parpadea en la barra de tareas.
    /// </summary>
    public void BringToFront() => InvokeOnWindow(form =>
    {
        if (form.WindowState == FormWindowState.Minimized)
        {
            form.WindowState = FormWindowState.Normal;
        }

        form.Activate();
    });

    public void Dispose() => InvokeOnWindow(form => form.Close());

    private void Run()
    {
        try
        {
            WinFormsSetup.EnsureConfigured();

            using Form form = CreateForm();
            _form = form;
            Application.Run(form);
        }
        catch (Exception exception)
        {
            _opened.TrySetException(exception);
        }
        finally
        {
            _opened.TrySetException(new InvalidOperationException("The pairing window was closed."));
            _closed.TrySetResult();
        }
    }

    private Form CreateForm()
    {
        var form = new Form
        {
            Text = "STDesk · Emparejar móvil",
            FormBorderStyle = FormBorderStyle.FixedSingle,
            MaximizeBox = false,
            StartPosition = FormStartPosition.CenterScreen,
            BackColor = Background,
            ShowIcon = false,
        };
        float scale = form.DeviceDpi / 96f;
        form.ClientSize = new Size((int)(LogicalClientSize.Width * scale), (int)(LogicalClientSize.Height * scale));

        var webView = new WebView2 { Dock = DockStyle.Fill, DefaultBackgroundColor = Background };
        _webView = webView;
        form.Controls.Add(webView);

        form.HandleCreated += (_, _) => UseDarkTitleBar(form.Handle);
        form.Shown += async (_, _) =>
        {
            form.Activate();
            try
            {
                await InitializeWebViewAsync(webView);
                _opened.TrySetResult();
            }
            catch (Exception exception) when (exception is not OutOfMemoryException)
            {
                _opened.TrySetException(exception);
                form.Close();
            }
        };

        return form;
    }

    private async Task InitializeWebViewAsync(WebView2 webView)
    {
        // Datos de WebView2 (caché, etc.) en la carpeta de STDesk, no junto al programa.
        CoreWebView2Environment environment = await CoreWebView2Environment.CreateAsync(
            browserExecutableFolder: null,
            userDataFolder: Path.Combine(ProtectedFile.DataDirectory, "WebView2"));
        await webView.EnsureCoreWebView2Async(environment);

        CoreWebView2 core = webView.CoreWebView2;
        core.Settings.AreDefaultContextMenusEnabled = false;
        core.Settings.AreDevToolsEnabled = false;
        core.Settings.AreBrowserAcceleratorKeysEnabled = false;
        core.Settings.IsZoomControlEnabled = false;
        core.Settings.IsStatusBarEnabled = false;
        core.Settings.IsGeneralAutofillEnabled = false;
        core.Settings.IsPasswordAutosaveEnabled = false;

        // La página solo puede estar en su propia carpeta: nada de navegar ni abrir ventanas.
        core.SetVirtualHostNameToFolderMapping(HostName, PageFolder, CoreWebView2HostResourceAccessKind.Deny);
        core.NavigationStarting += (_, args) => args.Cancel = !args.Uri.StartsWith($"https://{HostName}/", StringComparison.Ordinal);
        core.NewWindowRequested += (_, args) => args.Handled = true;

        // La página avisa al cargar ("ready") y se le reenvía el estado actual.
        core.WebMessageReceived += (_, args) =>
        {
            if (args.WebMessageAsJson.Contains("\"ready\"", StringComparison.Ordinal) && _lastMessage is not null)
            {
                core.PostWebMessageAsJson(_lastMessage);
            }
        };

        core.Navigate(StartUrl);
    }

    private void Post(object message)
    {
        string json = JsonSerializer.Serialize(message, message.GetType(), JsonOptions);
        InvokeOnWindow(_ =>
        {
            _lastMessage = json;
            _webView?.CoreWebView2?.PostWebMessageAsJson(json);
        });
    }

    /// <summary>Ejecuta <paramref name="action"/> en el hilo de la ventana, si sigue abierta.</summary>
    private void InvokeOnWindow(Action<Form> action)
    {
        Form? form = _form;
        if (form is null || form.IsDisposed || !form.IsHandleCreated)
        {
            return;
        }

        try
        {
            form.BeginInvoke(() =>
            {
                if (!form.IsDisposed)
                {
                    action(form);
                }
            });
        }
        catch (InvalidOperationException)
        {
            // La ventana se cerró justo ahora.
        }
    }

    /// <summary>
    /// Barra de título oscura, y en Windows 11 del mismo azul que la página. En versiones que no lo
    /// admiten, Windows ignora la petición y se queda la barra normal.
    /// </summary>
    private static void UseDarkTitleBar(IntPtr handle)
    {
        int enabled = 1;
        _ = DwmSetWindowAttribute(handle, DwmwaUseImmersiveDarkMode, ref enabled, sizeof(int));

        // COLORREF es 0x00BBGGRR.
        int caption = (Background.B << 16) | (Background.G << 8) | Background.R;
        _ = DwmSetWindowAttribute(handle, DwmwaCaptionColor, ref caption, sizeof(int));
        int text = 0x00FFFFFF;
        _ = DwmSetWindowAttribute(handle, DwmwaTextColor, ref text, sizeof(int));
    }

    private const int DwmwaUseImmersiveDarkMode = 20;
    private const int DwmwaCaptionColor = 35;
    private const int DwmwaTextColor = 36;

    // DllImport y no LibraryImport: este pasa "ref int" sin necesidad de código unsafe en el proyecto.
    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

    private sealed record CodeMessage(string Type, string Qr, string Link, long ExpiresAt);

    private sealed record PairedMessage(string Type, string DeviceName);
}
