using System.Buffers.Binary;
using System.IO.Pipes;
using STDesk.Integrations.Discord.Ports;

namespace STDesk.Integrations.Discord.Adapters;

/// <summary>
/// Canal local de Discord: una tubería con nombre (<c>\\.\pipe\discord-ipc-0</c>). Si hay
/// varios Discord abiertos (estable, PTB, Canary), cada uno usa el siguiente número.
/// </summary>
internal sealed class NamedPipeDiscordIpc : IDiscordIpc
{
    private const int MaxPipeIndex = 9;
    private static readonly TimeSpan ConnectTimeout = TimeSpan.FromMilliseconds(500);

    public async Task<IDiscordIpcConnection?> ConnectAsync(CancellationToken cancellationToken)
    {
        for (int index = 0; index <= MaxPipeIndex; index++)
        {
            var pipe = new NamedPipeClientStream(".", $"discord-ipc-{index}", PipeDirection.InOut, PipeOptions.Asynchronous);
            try
            {
                await pipe.ConnectAsync(ConnectTimeout, cancellationToken);
                return new Connection(pipe);
            }
            catch (Exception exception) when (exception is TimeoutException or IOException)
            {
                await pipe.DisposeAsync();
            }
        }

        return null;
    }

    /// <summary>
    /// Cada mensaje: 4 bytes con el código de operación, 4 con la longitud del JSON (los dos en
    /// little-endian) y el JSON en UTF-8.
    /// </summary>
    private sealed class Connection(NamedPipeClientStream pipe) : IDiscordIpcConnection
    {
        private const int HeaderSize = 8;

        /// <summary>Límite de un mensaje: protege la memoria si llega algo corrupto.</summary>
        private const int MaxMessageBytes = 4 * 1024 * 1024;

        public async Task SendAsync(DiscordOpcode opcode, ReadOnlyMemory<byte> json, CancellationToken cancellationToken)
        {
            byte[] message = new byte[HeaderSize + json.Length];
            BinaryPrimitives.WriteInt32LittleEndian(message, (int)opcode);
            BinaryPrimitives.WriteInt32LittleEndian(message.AsSpan(4), json.Length);
            json.Span.CopyTo(message.AsSpan(HeaderSize));
            await pipe.WriteAsync(message, cancellationToken);
            await pipe.FlushAsync(cancellationToken);
        }

        public async Task<DiscordFrame> ReceiveAsync(CancellationToken cancellationToken)
        {
            byte[] header = new byte[HeaderSize];
            await pipe.ReadExactlyAsync(header, cancellationToken);
            var opcode = (DiscordOpcode)BinaryPrimitives.ReadInt32LittleEndian(header);
            int length = BinaryPrimitives.ReadInt32LittleEndian(header.AsSpan(4));
            if (length is < 0 or > MaxMessageBytes)
            {
                throw new IOException($"Invalid Discord message length: {length}.");
            }

            byte[] json = new byte[length];
            await pipe.ReadExactlyAsync(json, cancellationToken);
            return new DiscordFrame(opcode, json);
        }

        public ValueTask DisposeAsync() => pipe.DisposeAsync();
    }
}
