namespace STDesk.Server.Security;

/// <summary>Pide mostrar el QR de emparejamiento (desde el icono o desde otra copia con <c>--emparejar</c>).</summary>
internal interface IPairingTrigger
{
    /// <summary>Abre la ventana del QR; si ya está abierta, la trae al frente.</summary>
    void RequestPairing();
}
