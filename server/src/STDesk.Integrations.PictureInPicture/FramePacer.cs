namespace STDesk.Integrations.PictureInPicture;

/// <summary>
/// Decide qué fotogramas capturados se envían para no pasar de un ritmo fijo (p. ej. 30 por
/// segundo), aunque la pantalla entregue más (60, 144...).
/// </summary>
/// <remarks>
/// Funciona con "citas": cada fotograma aceptado fija la siguiente cita un intervalo después de
/// la anterior, no después del fotograma. Exigir "33,3 ms desde el último" perdía fotogramas: en
/// una pantalla de 60 Hz llegan cada ~16,7 ms con algo de variación, y uno que llegaba a 33,2 ms
/// se descartaba y había que esperar al de 50 ms. Con citas y un margen de tolerancia, la media
/// queda en el ritmo pedido.
/// </remarks>
internal sealed class FramePacer
{
    private readonly TimeSpan _interval;
    private readonly TimeSpan _tolerance;
    private TimeSpan? _nextDue;

    /// <param name="framesPerSecond">Ritmo máximo.</param>
    /// <param name="tolerance">Cuánto antes de la cita se acepta un fotograma (unos 8 ms: medio
    /// fotograma de una pantalla de 60 Hz).</param>
    public FramePacer(int framesPerSecond, TimeSpan tolerance)
    {
        _interval = TimeSpan.FromSeconds(1.0 / framesPerSecond);
        _tolerance = tolerance;
    }

    /// <summary>true si el fotograma que llega en <paramref name="now"/> se debe enviar.</summary>
    /// <param name="now">Momento de llegada, medido desde cualquier origen fijo.</param>
    public bool TryAccept(TimeSpan now)
    {
        if (_nextDue is { } due && now < due - _tolerance)
        {
            return false;
        }

        // Si hubo un parón (la ventana no cambió durante un rato), se empieza de nuevo desde ahora
        // en lugar de enviar una ráfaga para "recuperar" las citas perdidas.
        _nextDue = _nextDue is { } previous && now - previous < _interval
            ? previous + _interval
            : now + _interval;
        return true;
    }
}
