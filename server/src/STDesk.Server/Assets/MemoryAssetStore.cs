using System.Security.Cryptography;
using STDesk.Core.Assets;

namespace STDesk.Server.Assets;

/// <summary>Archivo guardado en <see cref="MemoryAssetStore"/>.</summary>
internal sealed record Asset(byte[] Content, string ContentType);

/// <summary>
/// <see cref="IAssetStore"/> en memoria. Guarda los últimos <see cref="Capacity"/> archivos y
/// descarta los más antiguos: solo hacen falta las carátulas de lo que suena ahora.
/// </summary>
internal sealed class MemoryAssetStore : IAssetStore
{
    /// <summary>Máximo de archivos guardados a la vez.</summary>
    public const int Capacity = 64;

    private readonly Lock _lock = new();
    private readonly Dictionary<string, Asset> _assets = [];

    // Orden de llegada, para saber cuál descartar primero (el más antiguo va delante).
    private readonly LinkedList<string> _order = new();

    public string Add(byte[] content, string contentType)
    {
        // Id = primeros 16 caracteres del SHA-256 del contenido: misma imagen, mismo id.
        string id = Convert.ToHexStringLower(SHA256.HashData(content))[..16];

        lock (_lock)
        {
            if (_assets.ContainsKey(id))
            {
                // Ya estaba: pasa a ser el más reciente.
                _order.Remove(id);
                _order.AddLast(id);
                return id;
            }

            _assets[id] = new Asset(content, contentType);
            _order.AddLast(id);

            while (_order.Count > Capacity)
            {
                _assets.Remove(_order.First!.Value);
                _order.RemoveFirst();
            }
        }

        return id;
    }

    /// <summary>Busca un archivo por id. false si no existe o ya se descartó.</summary>
    public bool TryGet(string id, out Asset? asset)
    {
        lock (_lock)
        {
            return _assets.TryGetValue(id, out asset);
        }
    }
}
