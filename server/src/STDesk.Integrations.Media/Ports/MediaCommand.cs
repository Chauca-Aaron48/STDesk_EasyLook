namespace STDesk.Integrations.Media.Ports;

/// <summary>Comandos de reproducción que se pueden enviar a una sesión.</summary>
/// <remarks>
/// Un enum en lugar de un método por comando: así el puerto tiene un único método de envío y
/// la lógica común (elegir la sesión, el respaldo con teclas...) no se repite tres veces.
/// </remarks>
public enum MediaCommand
{
    TogglePlayPause,
    NextTrack,
    PreviousTrack,
}
