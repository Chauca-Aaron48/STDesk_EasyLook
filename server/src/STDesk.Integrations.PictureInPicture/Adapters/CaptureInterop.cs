using System.Runtime.InteropServices;
using Windows.Graphics.Capture;
using Windows.Graphics.DirectX.Direct3D11;
using WinRT;

namespace STDesk.Integrations.PictureInPicture.Adapters;

/// <summary>
/// Las dos piezas de Windows.Graphics.Capture que .NET no expone directamente: crear un
/// dispositivo Direct3D y crear el elemento a capturar a partir de una ventana (HWND).
/// </summary>
/// <remarks>
/// Ambas son funciones COM/Win32 "clásicas". Se devuelve el objeto WinRT equivalente para
/// que el resto del código use la API normal de .NET.
/// </remarks>
internal static unsafe partial class CaptureInterop
{
    private const int DriverTypeHardware = 1;

    /// <summary>Rasterizador por software: para PCs sin GPU utilizable (p. ej. por escritorio remoto).</summary>
    private const int DriverTypeWarp = 5;

    private const uint CreateDeviceBgraSupport = 0x20;
    private const uint D3D11SdkVersion = 7;

    private static readonly Guid DxgiDeviceIid = new("54EC77FA-1377-44E6-8C32-88FD5F44C84C");
    private static readonly Guid GraphicsCaptureItemInteropIid = new("3628E81B-3CAC-4C60-B7F4-23CE0E0C3356");
    private static readonly Guid GraphicsCaptureItemIid = new("79C3F95B-31F7-4EC2-A464-632EF5D30760");

    /// <summary>Dispositivo Direct3D 11 en el formato que pide la captura.</summary>
    public static IDirect3DDevice CreateDevice()
    {
        int result = D3D11CreateDevice(0, DriverTypeHardware, 0, CreateDeviceBgraSupport, 0, 0,
            D3D11SdkVersion, out nint device, out _, out nint context);
        if (result < 0)
        {
            result = D3D11CreateDevice(0, DriverTypeWarp, 0, CreateDeviceBgraSupport, 0, 0,
                D3D11SdkVersion, out device, out _, out context);
        }

        Marshal.ThrowExceptionForHR(result);
        try
        {
            Marshal.ThrowExceptionForHR(Marshal.QueryInterface(device, in DxgiDeviceIid, out nint dxgiDevice));
            try
            {
                Marshal.ThrowExceptionForHR(CreateDirect3D11DeviceFromDXGIDevice(dxgiDevice, out nint winrtDevice));
                try
                {
                    // FromAbi suma su propia referencia: la nuestra se libera en el finally.
                    return MarshalInterface<IDirect3DDevice>.FromAbi(winrtDevice);
                }
                finally
                {
                    Marshal.Release(winrtDevice);
                }
            }
            finally
            {
                Marshal.Release(dxgiDevice);
            }
        }
        finally
        {
            Marshal.Release(context);
            Marshal.Release(device);
        }
    }

    /// <summary>Elemento capturable para la ventana <paramref name="window"/>.</summary>
    public static GraphicsCaptureItem CreateItemForWindow(nint window)
    {
        using IObjectReference factory = ActivationFactory.Get("Windows.Graphics.Capture.GraphicsCaptureItem");
        Marshal.ThrowExceptionForHR(Marshal.QueryInterface(factory.ThisPtr, in GraphicsCaptureItemInteropIid, out nint interop));
        try
        {
            // IGraphicsCaptureItemInterop: tras los 3 métodos de IUnknown, el 4.º (índice 3)
            // es CreateForWindow(HWND, REFIID, void**). Se llama por su posición en la vtable.
            void** vtable = *(void***)interop;
            var createForWindow = (delegate* unmanaged[Stdcall]<nint, nint, Guid*, nint*, int>)vtable[3];

            Guid itemIid = GraphicsCaptureItemIid;
            nint item;
            Marshal.ThrowExceptionForHR(createForWindow(interop, window, &itemIid, &item));
            try
            {
                return GraphicsCaptureItem.FromAbi(item);
            }
            finally
            {
                Marshal.Release(item);
            }
        }
        finally
        {
            Marshal.Release(interop);
        }
    }

    [LibraryImport("d3d11.dll")]
    private static partial int D3D11CreateDevice(
        nint adapter,
        int driverType,
        nint software,
        uint flags,
        nint featureLevels,
        uint featureLevelCount,
        uint sdkVersion,
        out nint device,
        out int featureLevel,
        out nint immediateContext);

    [LibraryImport("d3d11.dll")]
    private static partial int CreateDirect3D11DeviceFromDXGIDevice(nint dxgiDevice, out nint graphicsDevice);
}
