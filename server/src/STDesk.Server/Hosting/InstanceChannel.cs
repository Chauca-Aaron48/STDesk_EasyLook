using System.IO.Pipes;
using System.Security.Principal;
using System.Text.Json;

namespace STDesk.Server.Hosting;

/// <summary>
/// Lo que una segunda copia de STDesk le pide a la que está en marcha: lo mismo que indicaban sus
/// argumentos. Sin ninguno, solo "avisa de que ya estás abierto".
/// </summary>
internal sealed record InstanceRequest(bool Pair, bool ListDevices, bool ForgetDevices, string? ForgetDevice)
{
    public static InstanceRequest From(StartupArguments startup) =>
        new(startup.ForcePairing, startup.ListDevices, startup.ForgetDevices, startup.ForgetDevice);

    /// <summary>true si no pide nada concreto (se abrió el programa otra vez).</summary>
    public bool IsActivation => !Pair && !ListDevices && !ForgetDevices && ForgetDevice is null;

    /// <summary>Resumen para el log (sin nada sensible: como mucho, el nombre de un móvil).</summary>
    public string Describe() => this switch
    {
        { ListDevices: true } => StartupArguments.ListDevicesFlag,
        { IsActivation: true } => "open",
        _ => string.Join(' ', new[]
        {
            ForgetDevices ? StartupArguments.ForgetDevicesFlag : null,
            ForgetDevice is null ? null : $"{StartupArguments.ForgetDeviceFlag} \"{ForgetDevice}\"",
            Pair ? StartupArguments.PairFlag : null,
        }.Where(part => part is not null)),
    };
}

/// <summary>La respuesta: lo que la segunda copia enseña en su consola y su código de salida.</summary>
internal sealed record InstanceResponse(int ExitCode, string Output);

/// <summary>
/// Canal local entre procesos de STDesk (un <i>named pipe</i> de Windows): un mensaje JSON de una
/// línea en cada sentido.
/// </summary>
/// <remarks>
/// <see cref="PipeOptions.CurrentUserOnly"/> en los dos extremos: solo procesos del mismo usuario de
/// Windows pueden hablar con el servidor, y el cliente comprueba que el servidor también es suyo
/// (otro usuario no puede hacerse pasar por STDesk). No sale del PC: no hay red de por medio.
/// </remarks>
internal static class InstanceChannel
{
    /// <summary>Un mensaje nunca necesita más: así un cliente no puede llenar la memoria.</summary>
    public const int MaxMessageBytes = 64 * 1024;

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    /// <summary>Nombre del canal, distinto para cada usuario de Windows.</summary>
    public static string DefaultPipeName { get; } =
        "STDesk.Server." + (WindowsIdentity.GetCurrent().User?.Value ?? Environment.UserName);

    /// <summary>Crea el extremo del servidor (el proceso que está en marcha).</summary>
    public static NamedPipeServerStream CreateServer(string pipeName) => new(
        pipeName,
        PipeDirection.InOut,
        maxNumberOfServerInstances: 1,
        PipeTransmissionMode.Byte,
        PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);

    /// <summary>
    /// Envía <paramref name="request"/> al proceso en marcha y espera su respuesta. Es síncrono a
    /// propósito: se llama desde el principio de <c>Program.cs</c>, antes de arrancar nada.
    /// </summary>
    /// <exception cref="TimeoutException">El proceso en marcha no aceptó la conexión a tiempo.</exception>
    /// <exception cref="IOException">La conexión se cortó o la respuesta no se entiende.</exception>
    public static InstanceResponse Send(string pipeName, InstanceRequest request, TimeSpan timeout)
    {
        using var pipe = new NamedPipeClientStream(".", pipeName, PipeDirection.InOut, PipeOptions.CurrentUserOnly);
        pipe.Connect(timeout);
        Write(pipe, request);
        return Read<InstanceResponse>(pipe) ?? throw new IOException("The running STDesk closed the connection without answering.");
    }

    public static void Write<T>(Stream stream, T message)
    {
        byte[] line = [.. JsonSerializer.SerializeToUtf8Bytes(message, JsonOptions), (byte)'\n'];
        stream.Write(line);
        stream.Flush();
    }

    public static async Task WriteAsync<T>(Stream stream, T message, CancellationToken cancellationToken)
    {
        byte[] line = [.. JsonSerializer.SerializeToUtf8Bytes(message, JsonOptions), (byte)'\n'];
        await stream.WriteAsync(line, cancellationToken);
        await stream.FlushAsync(cancellationToken);
    }

    /// <summary>Lee un mensaje (hasta el salto de línea), o null si el otro lado cerró sin enviar nada.</summary>
    /// <exception cref="IOException">El mensaje es demasiado grande o no es JSON válido.</exception>
    public static T? Read<T>(Stream stream)
        where T : class
    {
        var buffer = new MemoryStream();
        int next;
        while ((next = stream.ReadByte()) is not -1 and not '\n')
        {
            AppendChecked(buffer, (byte)next);
        }

        return Deserialize<T>(buffer, ended: next == -1);
    }

    /// <inheritdoc cref="Read{T}(Stream)"/>
    public static async Task<T?> ReadAsync<T>(Stream stream, CancellationToken cancellationToken)
        where T : class
    {
        var buffer = new MemoryStream();
        byte[] one = new byte[1];
        bool ended = false;
        while (true)
        {
            if (await stream.ReadAsync(one, cancellationToken) == 0)
            {
                ended = true;
                break;
            }

            if (one[0] == '\n')
            {
                break;
            }

            AppendChecked(buffer, one[0]);
        }

        return Deserialize<T>(buffer, ended);
    }

    private static void AppendChecked(MemoryStream buffer, byte value)
    {
        if (buffer.Length >= MaxMessageBytes)
        {
            throw new IOException($"Message larger than {MaxMessageBytes} bytes.");
        }

        buffer.WriteByte(value);
    }

    private static T? Deserialize<T>(MemoryStream buffer, bool ended)
        where T : class
    {
        if (buffer.Length == 0 && ended)
        {
            return null;
        }

        try
        {
            return JsonSerializer.Deserialize<T>(buffer.GetBuffer().AsSpan(0, (int)buffer.Length), JsonOptions)
                ?? throw new IOException("Empty message.");
        }
        catch (JsonException exception)
        {
            throw new IOException("Message is not valid JSON.", exception);
        }
    }
}
