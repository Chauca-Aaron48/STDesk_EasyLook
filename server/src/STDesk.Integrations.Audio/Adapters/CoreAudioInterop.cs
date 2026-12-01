using System.Runtime.InteropServices;

namespace STDesk.Integrations.Audio.Adapters;

// ─────────────────────────────────────────────────────────────────────────────
// Declaraciones COM de Core Audio (mmdeviceapi.h y audiopolicy.h del SDK de Windows).
//
// Una interfaz COM es una tabla de punteros a función (vtable), igual que una clase de C++
// con métodos virtuales puros. Al declararla aquí con [ComImport], .NET llama a cada método
// por su POSICIÓN en la tabla, no por su nombre. Por eso:
//   • los métodos deben estar en el mismo orden que en el .h;
//   • hay que declarar también los que no usamos (sirven de "relleno" para la posición);
//   • una interfaz "derivada" (IAudioSessionControl2) repite los métodos de la base, porque
//     [ComImport] no hereda vtables.
// El HRESULT de retorno se convierte en excepción automáticamente, salvo con [PreserveSig].
// ─────────────────────────────────────────────────────────────────────────────

/// <summary>Dirección del audio de un dispositivo.</summary>
internal enum DataFlow
{
    /// <summary>Salida: altavoces, auriculares.</summary>
    Render = 0,
}

/// <summary>Para qué usa Windows el dispositivo por defecto.</summary>
internal enum DeviceRole
{
    /// <summary>Música y vídeo (el que se elige en "Dispositivos predeterminados").</summary>
    Multimedia = 1,
}

/// <summary>Estado de una sesión de audio.</summary>
internal enum AudioSessionState
{
    Inactive = 0,
    Active = 1,

    /// <summary>La app se cerró; la sesión ya no aparece en el mezclador.</summary>
    Expired = 2,
}

/// <summary>Clase COM que se crea con <c>new</c> (equivale a CoCreateInstance).</summary>
[ComImport]
[Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")]
internal class MMDeviceEnumeratorComObject
{
}

[ComImport]
[Guid("A95664D2-9614-4F35-A746-DE8DB63617E6")]
[InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IMMDeviceEnumerator
{
    void EnumAudioEndpoints(DataFlow dataFlow, uint stateMask, out IntPtr devices);

    void GetDefaultAudioEndpoint(DataFlow dataFlow, DeviceRole role, out IMMDevice endpoint);
}

[ComImport]
[Guid("D666063F-1587-4E43-81F1-B948E807363F")]
[InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IMMDevice
{
    /// <summary>Pide al dispositivo uno de sus servicios (aquí, el gestor de sesiones).</summary>
    void Activate(
        ref Guid interfaceId,
        uint classContext,
        IntPtr activationParams,
        [MarshalAs(UnmanagedType.IUnknown)] out object service);
}

[ComImport]
[Guid("77AA99A0-1BD6-484F-8BC7-2C654C9A9B6F")]
[InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IAudioSessionManager2
{
    // Métodos de IAudioSessionManager (la interfaz base).
    void GetAudioSessionControl(IntPtr sessionGuid, uint streamFlags, out IntPtr sessionControl);

    void GetSimpleAudioVolume(IntPtr sessionGuid, uint streamFlags, out IntPtr audioVolume);

    // Métodos propios de IAudioSessionManager2.
    void GetSessionEnumerator(out IAudioSessionEnumerator sessionEnumerator);
}

[ComImport]
[Guid("E2F5BB11-0570-40CA-ACDD-3AA01277DEE8")]
[InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IAudioSessionEnumerator
{
    void GetCount(out int sessionCount);

    // Se recibe como IUnknown y luego se convierte (cast = QueryInterface) a la interfaz que
    // se necesite: IAudioSessionControl2 o ISimpleAudioVolume, que son el mismo objeto.
    void GetSession(int sessionIndex, [MarshalAs(UnmanagedType.IUnknown)] out object session);
}

[ComImport]
[Guid("BFB7FF88-7239-4FC9-8FA2-07C950BE9C6D")]
[InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IAudioSessionControl2
{
    // Métodos de IAudioSessionControl (la interfaz base).
    void GetState(out AudioSessionState state);

    void GetDisplayName([MarshalAs(UnmanagedType.LPWStr)] out string displayName);

    void SetDisplayName([MarshalAs(UnmanagedType.LPWStr)] string displayName, ref Guid eventContext);

    void GetIconPath([MarshalAs(UnmanagedType.LPWStr)] out string iconPath);

    void SetIconPath([MarshalAs(UnmanagedType.LPWStr)] string iconPath, ref Guid eventContext);

    void GetGroupingParam(out Guid groupingParam);

    void SetGroupingParam(ref Guid groupingParam, ref Guid eventContext);

    void RegisterAudioSessionNotification(IntPtr client);

    void UnregisterAudioSessionNotification(IntPtr client);

    // Métodos propios de IAudioSessionControl2.
    void GetSessionIdentifier([MarshalAs(UnmanagedType.LPWStr)] out string identifier);

    void GetSessionInstanceIdentifier([MarshalAs(UnmanagedType.LPWStr)] out string identifier);

    void GetProcessId(out uint processId);

    /// <summary>S_OK (0) si es la sesión de "Sonidos del sistema"; S_FALSE (1) si no.</summary>
    /// <remarks>[PreserveSig]: S_FALSE no es un error, así que se lee el HRESULT tal cual.</remarks>
    [PreserveSig]
    int IsSystemSoundsSession();

    void SetDuckingPreference([MarshalAs(UnmanagedType.Bool)] bool optOut);
}

/// <summary>El volumen y el silencio de una sesión: lo que mueve la barra del mezclador.</summary>
[ComImport]
[Guid("87CE5498-68D6-44E5-9215-6DA47EF883D8")]
[InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface ISimpleAudioVolume
{
    // El nivel va de 0.0 a 1.0. eventContext identifica quién hizo el cambio (aquí, nadie: Guid.Empty).
    void SetMasterVolume(float level, ref Guid eventContext);

    void GetMasterVolume(out float level);

    // UnmanagedType.Bool: el BOOL de Win32 ocupa 4 bytes (en COM, bool se pasaría como VARIANT_BOOL de 2).
    void SetMute([MarshalAs(UnmanagedType.Bool)] bool isMuted, ref Guid eventContext);

    void GetMute([MarshalAs(UnmanagedType.Bool)] out bool isMuted);
}
