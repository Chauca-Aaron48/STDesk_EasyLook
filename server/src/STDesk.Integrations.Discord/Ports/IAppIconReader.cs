namespace STDesk.Integrations.Discord.Ports;

/// <summary>Puerto: lee el icono de la app de Discord instalada, para su tarjeta en el teléfono.</summary>
public interface IAppIconReader
{
    Task<IconImage?> ReadAsync(string app, CancellationToken cancellationToken);
}

/// <summary>Una imagen y su tipo MIME.</summary>
public sealed record IconImage(byte[] Content, string ContentType);
