// Los tests llaman a LogInformation directamente: el rendimiento del log no importa aquí.
#pragma warning disable CA1848, CA1873

using Microsoft.Extensions.Logging;
using STDesk.Server.Hosting;
using STDesk.Server.Logging;
using STDesk.Server.Ui;

namespace STDesk.Server.Tests;

/// <summary>Iniciar con Windows, logs en archivo y la marca de instancia única.</summary>
public sealed class BackgroundHostingTests : IDisposable
{
    private const string Exe = @"C:\Program Files\STDesk\STDesk.Server.exe";

    private readonly TemporaryDirectory _directory = new();

    public void Dispose() => _directory.Dispose();

    // ── Iniciar con Windows ─────────────────────────────────────────────────

    [Fact]
    public void StartWithWindows_IsOffUntilEnabled()
    {
        var registration = new StartupRegistration(new FakeRunKey(), Exe);

        Assert.True(registration.IsAvailable);
        Assert.False(registration.IsEnabled);
    }

    [Fact]
    public void StartWithWindows_Enable_SavesTheQuotedPath_AndDisableRemovesIt()
    {
        var runKey = new FakeRunKey();
        var registration = new StartupRegistration(runKey, Exe);

        registration.SetEnabled(true);
        Assert.Equal($"\"{Exe}\"", runKey.Values[StartupRegistration.ValueName]);
        Assert.True(registration.IsEnabled);

        registration.SetEnabled(false);
        Assert.Empty(runKey.Values);
        Assert.False(registration.IsEnabled);
    }

    [Fact]
    public void StartWithWindows_WithoutAnExe_IsUnavailableAndSavesNothing()
    {
        var runKey = new FakeRunKey();
        var registration = new StartupRegistration(runKey, executablePath: null);

        registration.SetEnabled(true);

        Assert.False(registration.IsAvailable);
        Assert.Empty(runKey.Values);
    }

    [Fact]
    public void UpdatePathIfMoved_PointsAnOldEntryToThisCopy_ButDoesNotEnableIt()
    {
        var runKey = new FakeRunKey();
        new StartupRegistration(runKey, Exe).UpdatePathIfMoved();
        Assert.Empty(runKey.Values); // desactivado: sigue desactivado

        runKey.Values[StartupRegistration.ValueName] = "\"D:\\old\\STDesk.Server.exe\"";
        new StartupRegistration(runKey, Exe).UpdatePathIfMoved();

        Assert.Equal($"\"{Exe}\"", runKey.Values[StartupRegistration.ValueName]);
    }

    // ── Logs en archivo ─────────────────────────────────────────────────────

    [Fact]
    public void FileLogger_WritesOneLinePerMessageInTodaysFile()
    {
        var time = new ManualTimeProvider();
        using (var provider = new FileLoggerProvider(_directory.Path, time))
        {
            ILogger logger = provider.CreateLogger("STDesk.Test");
            logger.LogInformation("Client connected from {Address}", "192.168.1.20");
            logger.LogWarning("Something odd");
        }

        string[] lines = File.ReadAllLines(TodaysFile(time));
        Assert.Equal(2, lines.Length);
        Assert.Contains("info STDesk.Test: Client connected from 192.168.1.20", lines[0], StringComparison.Ordinal);
        Assert.Contains("warn STDesk.Test: Something odd", lines[1], StringComparison.Ordinal);
    }

    [Fact]
    public void FileLogger_StartsANewFileEachDay()
    {
        var time = new ManualTimeProvider();
        using var provider = new FileLoggerProvider(_directory.Path, time);
        ILogger logger = provider.CreateLogger("STDesk");

        logger.LogInformation("day one");
        string firstFile = TodaysFile(time);
        time.Advance(TimeSpan.FromDays(1));
        logger.LogInformation("day two");

        Assert.NotEqual(firstFile, TodaysFile(time));
        Assert.Contains("day two", ReadShared(TodaysFile(time)), StringComparison.Ordinal);
        Assert.DoesNotContain("day two", ReadShared(firstFile), StringComparison.Ordinal);
    }

    [Fact]
    public void FileLogger_DeletesFilesOlderThanAWeek_AndKeepsTheRest()
    {
        var time = new ManualTimeProvider();
        DateOnly today = DateOnly.FromDateTime(time.GetLocalNow().DateTime);
        Directory.CreateDirectory(_directory.Path);
        string old = FileLoggerProvider.FileFor(_directory.Path, today.AddDays(-FileLoggerProvider.RetainedDays));
        string recent = FileLoggerProvider.FileFor(_directory.Path, today.AddDays(-(FileLoggerProvider.RetainedDays - 1)));
        string unrelated = _directory.File("notes.txt");
        File.WriteAllText(old, "old");
        File.WriteAllText(recent, "recent");
        File.WriteAllText(unrelated, "mine");

        using var provider = new FileLoggerProvider(_directory.Path, time);

        Assert.False(File.Exists(old));
        Assert.True(File.Exists(recent));
        Assert.True(File.Exists(unrelated));
    }

    // ── Instancia única ─────────────────────────────────────────────────────

    [Fact]
    public void SingleInstance_OnlyTheFirstProcessGetsTheMark_UntilItReleasesIt()
    {
        string name = @"Local\STDesk.Tests." + Guid.NewGuid().ToString("N");

        // El mutex pertenece al hilo que lo toma: el "otro proceso" se simula con otro hilo.
        using (SingleInstance? first = SingleInstance.TryAcquire(name))
        {
            Assert.NotNull(first);
            Assert.Null(OnAnotherThread(() => SingleInstance.TryAcquire(name)));
        }

        SingleInstance? again = OnAnotherThread(() => SingleInstance.TryAcquire(name));
        Assert.NotNull(again);
        again.Dispose();
    }

    [Theory]
    [InlineData(0, "Ningún móvil emparejado")]
    [InlineData(1, "1 móvil emparejado")]
    [InlineData(3, "3 móviles emparejados")]
    public void TrayMenu_DescribesHowManyDevicesArePaired(int count, string expected)
    {
        Assert.Equal(expected, TrayIcon.DescribeDevices(count));
    }

    /// <summary>Lee un log que el servidor puede tener abierto (como un editor de texto).</summary>
    private static string ReadShared(string path)
    {
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }

    private string TodaysFile(ManualTimeProvider time) =>
        FileLoggerProvider.FileFor(_directory.Path, DateOnly.FromDateTime(time.GetLocalNow().DateTime));

    /// <summary>Ejecuta en un hilo aparte que termina enseguida (y suelta lo que haya tomado).</summary>
    private static T OnAnotherThread<T>(Func<T> action)
    {
        T result = default!;
        var thread = new Thread(() => result = action());
        thread.Start();
        thread.Join();
        return result;
    }

    private sealed class FakeRunKey : IRunKey
    {
        public Dictionary<string, string> Values { get; } = [];

        public string? GetValue(string name) => Values.GetValueOrDefault(name);

        public void SetValue(string name, string value) => Values[name] = value;

        public void DeleteValue(string name) => Values.Remove(name);
    }
}
