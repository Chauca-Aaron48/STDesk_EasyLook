using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;

namespace STDesk.Server.Security;

/// <summary>
/// Código de emparejamiento de un solo uso: el que va en el QR. Caduca a los
/// <see cref="Lifetime"/> y deja de valer en cuanto un móvil lo usa.
/// </summary>
/// <remarks>
/// Fuera del modo de emparejamiento no hay ningún código válido, así que <c>/pair</c> no acepta
/// a nadie. Un código de 128 bits aleatorios no se puede adivinar probando.
/// </remarks>
internal sealed class PairingSession
{
    public static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(5);

    private const int CodeBytes = 16;

    private readonly TimeProvider _timeProvider;
    private readonly Lock _lock = new();
    private byte[]? _code;
    private DateTimeOffset _expiresAt;
    private TaskCompletionSource _consumed = NewCompletionSource();
    private TaskCompletionSource<string> _paired = NewCompletionSource<string>();

    public PairingSession(TimeProvider timeProvider)
    {
        _timeProvider = timeProvider;
    }

    /// <summary>Se completa cuando un móvil usa el código actual.</summary>
    public Task Consumed
    {
        get
        {
            lock (_lock)
            {
                return _consumed.Task;
            }
        }
    }

    /// <summary>
    /// Se completa, con el nombre del móvil, cuando <c>/pair</c> termina de emparejarlo
    /// (<see cref="ReportPaired"/>). Es lo que espera la ventana para decir "¡Emparejado!".
    /// </summary>
    public Task<string> Paired
    {
        get
        {
            lock (_lock)
            {
                return _paired.Task;
            }
        }
    }

    /// <summary>Cuándo caduca el código actual.</summary>
    public DateTimeOffset ExpiresAt
    {
        get
        {
            lock (_lock)
            {
                return _expiresAt;
            }
        }
    }

    public bool IsActive
    {
        get
        {
            lock (_lock)
            {
                return _code is not null && _timeProvider.GetUtcNow() < _expiresAt;
            }
        }
    }

    /// <summary>Genera un código nuevo (invalida el anterior) y lo devuelve en Base64 URL.</summary>
    public string Start()
    {
        byte[] code = RandomNumberGenerator.GetBytes(CodeBytes);
        lock (_lock)
        {
            _code = code;
            _expiresAt = _timeProvider.GetUtcNow() + Lifetime;
            if (_consumed.Task.IsCompleted)
            {
                _consumed = NewCompletionSource();
            }

            if (_paired.Task.IsCompleted)
            {
                _paired = NewCompletionSource<string>();
            }
        }

        return Base64Url.EncodeToString(code);
    }

    /// <summary>Sale del modo de emparejamiento: ningún código vale hasta el próximo <see cref="Start"/>.</summary>
    public void Stop()
    {
        lock (_lock)
        {
            _code = null;
        }
    }

    /// <summary>true si <paramref name="candidate"/> es el código vigente; en ese caso deja de valer.</summary>
    public bool TryConsume(string candidate)
    {
        byte[] candidateBytes = Encoding.UTF8.GetBytes(candidate);
        lock (_lock)
        {
            if (_code is null || _timeProvider.GetUtcNow() >= _expiresAt)
            {
                return false;
            }

            byte[] expected = Encoding.UTF8.GetBytes(Base64Url.EncodeToString(_code));
            if (!CryptographicOperations.FixedTimeEquals(candidateBytes, expected))
            {
                return false;
            }

            _code = null;
            _consumed.TrySetResult();
            return true;
        }
    }

    /// <summary>El móvil que usó el código ya quedó guardado como emparejado.</summary>
    public void ReportPaired(string deviceName)
    {
        lock (_lock)
        {
            _paired.TrySetResult(deviceName);
        }
    }

    private static TaskCompletionSource NewCompletionSource() =>
        new(TaskCreationOptions.RunContinuationsAsynchronously);

    private static TaskCompletionSource<T> NewCompletionSource<T>() =>
        new(TaskCreationOptions.RunContinuationsAsynchronously);
}
