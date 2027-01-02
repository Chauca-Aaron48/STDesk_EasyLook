using System.Windows.Forms;

namespace STDesk.Server.Ui;

/// <summary>
/// Configuración de Windows Forms que solo se puede hacer una vez por proceso y antes de crear la
/// primera ventana. La ventana del QR y el icono viven en hilos distintos: el primero que llega la
/// hace y el otro espera a que termine.
/// </summary>
internal static class WinFormsSetup
{
    private static readonly Lock s_lock = new();
    private static bool s_configured;

    public static void EnsureConfigured()
    {
        lock (s_lock)
        {
            if (s_configured)
            {
                return;
            }

            // Texto, QR e icono nítidos en pantallas con escalado (125 %, 150 %...).
            Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
            Application.EnableVisualStyles();
            s_configured = true;
        }
    }
}
