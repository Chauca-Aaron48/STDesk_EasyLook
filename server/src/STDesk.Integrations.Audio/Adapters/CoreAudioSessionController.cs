using System.Diagnostics;
using System.Runtime.InteropServices;
using STDesk.Integrations.Audio.Ports;

namespace STDesk.Integrations.Audio.Adapters;

/// <summary>
/// Adaptador del mezclador de volumen con la API Core Audio de Windows (WASAPI).
/// </summary>
/// <remarks>
/// <para>
/// Cada app que reproduce sonido tiene una "sesión de audio" en el dispositivo de salida. El
/// mezclador de volumen de Windows muestra una barra por sesión; aquí se leen y cambian esas
/// mismas barras, así que el móvil y el mezclador siempre muestran lo mismo.
/// </para>
/// <para>
/// En cada llamada se vuelve a pedir el dispositivo por defecto: si cambias de altavoces a
/// auriculares, la siguiente llamada ya usa los auriculares sin reiniciar nada.
/// </para>
/// </remarks>
internal sealed class CoreAudioSessionController : IAudioSessionController
{
    // CLSCTX_ALL: el objeto COM puede crearse en este proceso o fuera de él (Windows decide).
    private const uint ClassContextAll = 0x17;

    // S_OK = "sí" en IsSystemSoundsSession.
    private const int ResultOk = 0;

    public Task<IReadOnlyList<AudioSessionInfo>> GetSessionsAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        using var scope = new ComScope();
        IReadOnlyList<AudioSessionInfo> sessions = EnumerateSessions(scope)
            // Una entrada por app: varias pestañas de Brave son varias sesiones del mismo proceso.
            .GroupBy(session => session.App, StringComparer.OrdinalIgnoreCase)
            .Select(group => new AudioSessionInfo(
                App: group.First().App,
                Level: group.Max(session => ReadLevel(session.Volume)),
                IsMuted: group.All(session => ReadMute(session.Volume))))
            // Orden estable: así dos lecturas iguales dan listas iguales y no se republican.
            .OrderBy(session => session.App, StringComparer.OrdinalIgnoreCase)
            .ToList();

        // Task.FromResult: las llamadas COM son inmediatas; no hace falta crear un hilo.
        return Task.FromResult(sessions);
    }

    public Task<bool> SetVolumeAsync(string app, int level, CancellationToken cancellationToken)
    {
        float scalar = Math.Clamp(level, 0, 100) / 100f;
        return Task.FromResult(ApplyToApp(
            app,
            volume =>
            {
                Guid eventContext = Guid.Empty;
                volume.SetMasterVolume(scalar, ref eventContext);
            },
            cancellationToken));
    }

    public Task<bool> SetMuteAsync(string app, bool isMuted, CancellationToken cancellationToken) =>
        Task.FromResult(ApplyToApp(
            app,
            volume =>
            {
                Guid eventContext = Guid.Empty;
                volume.SetMute(isMuted, ref eventContext);
            },
            cancellationToken));

    /// <summary>Aplica un cambio a todas las sesiones de una app. false si no tiene ninguna.</summary>
    private static bool ApplyToApp(string app, Action<ISimpleAudioVolume> change, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        using var scope = new ComScope();
        bool found = false;
        foreach (AppSession session in EnumerateSessions(scope))
        {
            if (session.App.Equals(app, StringComparison.OrdinalIgnoreCase))
            {
                change(session.Volume);
                found = true;
            }
        }

        return found;
    }

    /// <summary>
    /// Recorre las sesiones del dispositivo de salida por defecto, sin las caducadas ni los
    /// sonidos del sistema. Los objetos COM quedan a cargo de <paramref name="scope"/>.
    /// </summary>
    private static List<AppSession> EnumerateSessions(ComScope scope)
    {
        var deviceEnumerator = scope.Track((IMMDeviceEnumerator)new MMDeviceEnumeratorComObject());
        deviceEnumerator.GetDefaultAudioEndpoint(DataFlow.Render, DeviceRole.Multimedia, out IMMDevice device);
        scope.Track(device);

        Guid managerId = typeof(IAudioSessionManager2).GUID;
        device.Activate(ref managerId, ClassContextAll, IntPtr.Zero, out object managerObject);
        var manager = (IAudioSessionManager2)scope.Track(managerObject);

        manager.GetSessionEnumerator(out IAudioSessionEnumerator sessionEnumerator);
        scope.Track(sessionEnumerator);
        sessionEnumerator.GetCount(out int count);

        var sessions = new List<AppSession>(count);
        for (int index = 0; index < count; index++)
        {
            sessionEnumerator.GetSession(index, out object sessionObject);
            scope.Track(sessionObject);

            // El mismo objeto COM implementa las dos interfaces; el cast hace el QueryInterface.
            var control = (IAudioSessionControl2)sessionObject;
            control.GetState(out AudioSessionState state);
            if (state == AudioSessionState.Expired || control.IsSystemSoundsSession() == ResultOk)
            {
                continue;
            }

            control.GetProcessId(out uint processId);
            string? app = ProcessName(processId);
            if (app is not null)
            {
                sessions.Add(new AppSession(app, (ISimpleAudioVolume)sessionObject));
            }
        }

        return sessions;
    }

    /// <summary>Nombre del proceso ("Spotify", "brave"), o null si ya terminó.</summary>
    private static string? ProcessName(uint processId)
    {
        if (processId == 0)
        {
            return null;
        }

        try
        {
            using var process = Process.GetProcessById((int)processId);
            return process.ProcessName;
        }
        catch (Exception exception) when (exception is ArgumentException or InvalidOperationException)
        {
            // El proceso se cerró entre la enumeración y esta consulta.
            return null;
        }
    }

    private static int ReadLevel(ISimpleAudioVolume volume)
    {
        volume.GetMasterVolume(out float level);
        return (int)Math.Round(level * 100);
    }

    private static bool ReadMute(ISimpleAudioVolume volume)
    {
        volume.GetMute(out bool isMuted);
        return isMuted;
    }

    /// <summary>Una sesión de audio con el nombre de su app.</summary>
    private sealed record AppSession(string App, ISimpleAudioVolume Volume);

    /// <summary>
    /// Libera los objetos COM al salir del <c>using</c>, como un vector de
    /// <c>CComPtr</c> en C++, en lugar de esperar al recolector de basura.
    /// </summary>
    private sealed class ComScope : IDisposable
    {
        private readonly List<object> _objects = [];

        public T Track<T>(T comObject)
            where T : class
        {
            _objects.Add(comObject);
            return comObject;
        }

        public void Dispose()
        {
            // En orden inverso: primero lo último que se creó.
            for (int index = _objects.Count - 1; index >= 0; index--)
            {
                Marshal.ReleaseComObject(_objects[index]);
            }

            _objects.Clear();
        }
    }
}
