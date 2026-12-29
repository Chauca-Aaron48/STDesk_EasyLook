namespace STDesk.Integrations.Discord.Ports;

/// <summary>Puerto: abre el canal local de la app de escritorio de Discord.</summary>
public interface IDiscordIpc
{
    /// <summary>Conecta con Discord, o devuelve null si no está abierto.</summary>
    Task<IDiscordIpcConnection?> ConnectAsync(CancellationToken cancellationToken);
}

/// <summary>
/// Una conexión abierta con Discord. Cada mensaje es un "frame": un código de operación y un
/// JSON. Lanza <see cref="IOException"/> si Discord se cierra.
/// </summary>
public interface IDiscordIpcConnection : IAsyncDisposable
{
    Task SendAsync(DiscordOpcode opcode, ReadOnlyMemory<byte> json, CancellationToken cancellationToken);

    Task<DiscordFrame> ReceiveAsync(CancellationToken cancellationToken);
}

/// <summary>Códigos de operación del canal local de Discord.</summary>
public enum DiscordOpcode
{
    Handshake = 0,
    Frame = 1,
    Close = 2,
    Ping = 3,
    Pong = 4,
}

/// <summary>Un mensaje recibido de Discord.</summary>
public sealed record DiscordFrame(DiscordOpcode Opcode, ReadOnlyMemory<byte> Json);
