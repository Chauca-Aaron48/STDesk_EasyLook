using STDesk.Server.Security;
using STDesk.Server.Ui;

namespace STDesk.Server.Hosting;

/// <summary>
/// Ejecuta en el servidor en marcha lo que pide otra copia de STDesk. Los comandos de móviles
/// actúan sobre la lista que usa el servidor (memoria y archivo a la vez) y cortan las conexiones
/// al momento: así una revocación no se pierde ni espera a reiniciar.
/// </summary>
internal sealed class InstanceCommandHandler
{
    private readonly PairedDeviceStore _devices;
    private readonly DeviceRevoker _revoker;
    private readonly IPairingTrigger _pairing;
    private readonly IUserNotifier _notifier;

    public InstanceCommandHandler(
        PairedDeviceStore devices,
        DeviceRevoker revoker,
        IPairingTrigger pairing,
        IUserNotifier notifier)
    {
        _devices = devices;
        _revoker = revoker;
        _pairing = pairing;
        _notifier = notifier;
    }

    public InstanceResponse Handle(InstanceRequest request)
    {
        var output = new StringWriter();

        // Igual que sin servidor en marcha: --dispositivos solo muestra la lista.
        if (request.ListDevices)
        {
            DeviceCommands.PrintList(_devices.List(), output);
            return new InstanceResponse(0, output.ToString());
        }

        if (request.ForgetDevices)
        {
            _revoker.RevokeAll();
            output.WriteLine("Forgot all paired devices and closed their connections.");
        }
        else if (request.ForgetDevice is not null && !DeviceCommands.ForgetOne(_devices, _revoker, request.ForgetDevice, output))
        {
            return new InstanceResponse(1, output.ToString());
        }

        if (request.Pair)
        {
            _pairing.RequestPairing();
            output.WriteLine("The running STDesk is showing the pairing window.");
        }

        if (request.IsActivation)
        {
            _notifier.Notify("STDesk ya está en marcha", "Usa el icono junto al reloj para emparejar un móvil o salir.");
            output.WriteLine("STDesk is already running in the background (icon next to the clock).");
        }

        return new InstanceResponse(0, output.ToString());
    }
}
