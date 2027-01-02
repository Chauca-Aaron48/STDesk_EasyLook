namespace STDesk.Server.Hosting;

/// <summary>
/// Lo que hace una segunda copia de STDesk: no arranca otro servidor, sino que le pasa su orden
/// al que ya está en marcha, enseña la respuesta y termina con su código de salida.
/// </summary>
internal static class RunningInstance
{
    /// <summary>Tiempo para que el servidor en marcha acepte la conexión (puede estar arrancando).</summary>
    public static readonly TimeSpan ConnectTimeout = TimeSpan.FromSeconds(5);

    /// <param name="startup">Los argumentos de esta copia: son la orden que se envía.</param>
    /// <param name="pipeName">Canal del servidor en marcha (<see cref="InstanceChannel.DefaultPipeName"/>).</param>
    /// <param name="output">Donde se escribe la respuesta (la consola).</param>
    /// <param name="error">Donde se escribe si el servidor en marcha no responde.</param>
    /// <param name="timeout">Espera máxima para conectar; por defecto <see cref="ConnectTimeout"/>.</param>
    /// <returns>El código de salida que indicó el servidor en marcha, o 1 si no respondió.</returns>
    public static int Forward(
        StartupArguments startup,
        string pipeName,
        TextWriter output,
        TextWriter error,
        TimeSpan? timeout = null)
    {
        InstanceRequest request = InstanceRequest.From(startup);
        InstanceResponse response;
        try
        {
            response = InstanceChannel.Send(pipeName, request, timeout ?? ConnectTimeout);
        }
        catch (Exception exception) when (exception is TimeoutException or IOException or UnauthorizedAccessException)
        {
            error.WriteLine(
                $"STDesk is already running but did not answer ({exception.Message}). " +
                "Close it (tray icon > Salir, or Task Manager) and try again.");
            return 1;
        }

        output.Write(response.Output);
        if (request.IsActivation)
        {
            // Típico al depurar con Visual Studio mientras la copia en segundo plano sigue abierta.
            output.WriteLine("To run or debug this copy, first close the running one: tray icon > Salir.");
        }

        return response.ExitCode;
    }
}
