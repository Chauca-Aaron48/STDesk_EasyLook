namespace STDesk.Integrations.Media.Ports;

/// <summary>Carátula de lo que suena en una sesión (portada del álbum o miniatura del vídeo).</summary>
/// <param name="Content">Bytes de la imagen.</param>
/// <param name="ContentType">Tipo MIME, p. ej. "image/png".</param>
public sealed record MediaArtwork(byte[] Content, string ContentType);
