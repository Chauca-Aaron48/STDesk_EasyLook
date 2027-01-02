using System.Globalization;
using System.Text;

namespace STDesk.Server.Logging;

/// <summary>
/// Guarda los logs en <c>%LOCALAPPDATA%\STDesk\logs\stdesk-AAAAMMDD.log</c>, un archivo por día.
/// En segundo plano no hay consola: es la única forma de ver qué ha pasado.
/// </summary>
/// <remarks>
/// Al arrancar se borran los archivos de más de <see cref="RetainedDays"/> días, para que la
/// carpeta no crezca sin límite. Si no se puede escribir (disco lleno, carpeta bloqueada), el log
/// se pierde en silencio: nunca debe tumbar el servidor.
/// </remarks>
[ProviderAlias("File")]
internal sealed class FileLoggerProvider : ILoggerProvider
{
    /// <summary>Días de logs que se guardan.</summary>
    public const int RetainedDays = 7;

    private const string FilePrefix = "stdesk-";
    private const string FileExtension = ".log";
    private const string DateFormat = "yyyyMMdd";

    private readonly string _directory;
    private readonly TimeProvider _timeProvider;
    private readonly Lock _lock = new();
    private StreamWriter? _writer;
    private DateOnly _writerDate;

    public FileLoggerProvider(string directory, TimeProvider timeProvider)
    {
        _directory = directory;
        _timeProvider = timeProvider;
        DeleteOldFiles();
    }

    /// <summary>Carpeta por defecto: <c>%LOCALAPPDATA%\STDesk\logs</c>.</summary>
    public static string DefaultDirectory => Path.Combine(Security.ProtectedFile.DataDirectory, "logs");

    /// <summary>Archivo del día <paramref name="date"/> dentro de <paramref name="directory"/>.</summary>
    public static string FileFor(string directory, DateOnly date) =>
        Path.Combine(directory, FilePrefix + date.ToString(DateFormat, CultureInfo.InvariantCulture) + FileExtension);

    public ILogger CreateLogger(string categoryName) => new FileLogger(this, categoryName);

    public void Dispose()
    {
        lock (_lock)
        {
            _writer?.Dispose();
            _writer = null;
        }
    }

    private void Write(LogLevel level, string category, string message, Exception? exception)
    {
        DateTimeOffset now = _timeProvider.GetLocalNow();
        var line = new StringBuilder()
            .Append(now.ToString("yyyy-MM-dd HH:mm:ss.fff", CultureInfo.InvariantCulture))
            .Append(' ').Append(ShortName(level))
            .Append(' ').Append(category)
            .Append(": ").Append(message);
        if (exception is not null)
        {
            line.AppendLine().Append(exception);
        }

        lock (_lock)
        {
            try
            {
                WriterFor(DateOnly.FromDateTime(now.DateTime)).WriteLine(line);
            }
            catch (Exception writeError) when (writeError is IOException or UnauthorizedAccessException)
            {
                // Sin log antes que sin servidor.
            }
        }
    }

    /// <summary>El archivo del día; a medianoche se cierra el anterior y se abre uno nuevo.</summary>
    private StreamWriter WriterFor(DateOnly date)
    {
        if (_writer is not null && _writerDate == date)
        {
            return _writer;
        }

        _writer?.Dispose();
        Directory.CreateDirectory(_directory);

        // FileShare.ReadWrite: se puede abrir el log con el Bloc de notas mientras el servidor escribe.
        var stream = new FileStream(FileFor(_directory, date), FileMode.Append, FileAccess.Write, FileShare.ReadWrite);
        _writer = new StreamWriter(stream, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false)) { AutoFlush = true };
        _writerDate = date;
        return _writer;
    }

    private void DeleteOldFiles()
    {
        if (!Directory.Exists(_directory))
        {
            return;
        }

        DateOnly oldestKept = DateOnly.FromDateTime(_timeProvider.GetLocalNow().DateTime).AddDays(-(RetainedDays - 1));
        foreach (string path in Directory.EnumerateFiles(_directory, FilePrefix + "*" + FileExtension))
        {
            string datePart = Path.GetFileNameWithoutExtension(path)[FilePrefix.Length..];
            bool isOld = DateOnly.TryParseExact(datePart, DateFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out DateOnly date)
                && date < oldestKept;
            if (!isOld)
            {
                continue;
            }

            try
            {
                File.Delete(path);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                // Se intentará de nuevo en el próximo arranque.
            }
        }
    }

    private static string ShortName(LogLevel level) => level switch
    {
        LogLevel.Trace => "trce",
        LogLevel.Debug => "dbug",
        LogLevel.Information => "info",
        LogLevel.Warning => "warn",
        LogLevel.Error => "fail",
        LogLevel.Critical => "crit",
        _ => "none",
    };

    private sealed class FileLogger(FileLoggerProvider provider, string category) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => logLevel != LogLevel.None;

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
            if (IsEnabled(logLevel))
            {
                provider.Write(logLevel, category, formatter(state, exception), exception);
            }
        }
    }
}
