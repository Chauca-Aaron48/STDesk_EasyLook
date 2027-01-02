namespace STDesk.Server.Hosting;

/// <summary>
/// Marca "STDesk ya está en marcha" (un mutex con nombre de Windows). Solo un proceso puede
/// tenerla: los demás le envían su orden por <see cref="InstanceChannel"/> y se cierran.
/// </summary>
/// <remarks>
/// Sin esto, una segunda copia chocaría con el puerto 8765 y, peor, comandos como
/// <c>--olvidar-dispositivo</c> cambiarían el archivo de móviles sin que el servidor activo se
/// entere: seguiría aceptando al móvil revocado y, al guardar, lo volvería a añadir.
/// <para>
/// Windows libera la marca si el proceso termina, también si se cuelga o lo matan: la siguiente
/// copia la recibe como "abandonada" y la toma sin problema.
/// </para>
/// </remarks>
internal sealed class SingleInstance : IDisposable
{
    /// <summary>"Local\": uno por sesión de Windows (cada usuario conectado tiene la suya).</summary>
    public const string DefaultName = @"Local\STDesk.Server";

    private readonly Mutex _mutex;

    private SingleInstance(Mutex mutex)
    {
        _mutex = mutex;
    }

    /// <summary>La marca si este es el primer proceso, o null si ya hay otro en marcha.</summary>
    public static SingleInstance? TryAcquire(string name = DefaultName)
    {
        var mutex = new Mutex(initiallyOwned: false, name);
        try
        {
            if (mutex.WaitOne(TimeSpan.Zero))
            {
                return new SingleInstance(mutex);
            }
        }
        catch (AbandonedMutexException)
        {
            // El proceso anterior terminó sin soltarla (se colgó o lo cerraron a la fuerza).
            return new SingleInstance(mutex);
        }

        mutex.Dispose();
        return null;
    }

    /// <summary>Suelta la marca. Tiene que llamarse desde el mismo hilo que la tomó.</summary>
    public void Dispose()
    {
        try
        {
            _mutex.ReleaseMutex();
        }
        catch (ApplicationException)
        {
            // Otro hilo: Windows la soltará igualmente al terminar el proceso.
        }

        _mutex.Dispose();
    }
}
