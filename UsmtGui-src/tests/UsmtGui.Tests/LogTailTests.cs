using System.Text;
using UsmtGui.Application.Progress;
using UsmtGui.Application.Workspace;
using UsmtGui.Infrastructure.Persistence;

namespace UsmtGui.Tests;

public sealed class LogTailTests : IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("usmtgui-log-").FullName;

    public void Dispose() => Directory.Delete(_dir, recursive: true);

    [Theory]
    [InlineData("2026-12-01 16:09:51, Info                  [0x000000] Iniciando", LogLevel.Info)]
    [InlineData("2026-12-01 16:09:51, Warning               [0x080000] Arquivo em uso", LogLevel.Warning)]
    [InlineData("2026-12-01 16:09:51, Error                 [0x000000] Falhou", LogLevel.Error)]
    [InlineData("texto solto", LogLevel.Info)]
    public void Log_level_is_parsed(string text, LogLevel expected) => Assert.Equal(expected, LogLine.Parse(text).Level);

    [Fact]
    public async Task Reads_only_complete_lines_and_the_rest_at_the_end()
    {
        var path = Path.Combine(_dir, "scan.log");
        await File.WriteAllTextAsync(path, "a, Info x\nb, Warning y\nparcial", Encoding.UTF8);

        var received = new List<LogLine>();
        using var stop = new CancellationTokenSource();
        var progress = new SyncProgress<IReadOnlyList<LogLine>>(received.AddRange);
        var follow = LogTail.FollowAsync(new PhysicalFileSystem(), path, progress, TimeProvider.System, TimeSpan.FromMilliseconds(20), stop.Token);

        await WaitUntil(() => received.Count >= 2);
        Assert.Equal(["a, Info x", "b, Warning y"], received.Select(l => l.Text));

        await File.AppendAllTextAsync(path, " continua\nc, Error z\n");
        await WaitUntil(() => received.Count >= 4);
        Assert.Equal("parcial continua", received[2].Text);
        Assert.Equal(LogLevel.Error, received[3].Level);

        await File.AppendAllTextAsync(path, "sem quebra");
        await stop.CancelAsync();
        await follow;
        Assert.Equal("sem quebra", received[^1].Text);
    }

    [Fact]
    public async Task Utf16_log_is_decoded()
    {
        var path = Path.Combine(_dir, "unicode.log");
        await File.WriteAllTextAsync(path, "ação, Info ok\n", Encoding.Unicode);

        var received = new List<LogLine>();
        using var stop = new CancellationTokenSource();
        await stop.CancelAsync();
        await LogTail.FollowAsync(new PhysicalFileSystem(), path, new SyncProgress<IReadOnlyList<LogLine>>(received.AddRange), TimeProvider.System, TimeSpan.FromMilliseconds(20), stop.Token);

        Assert.Equal("ação, Info ok", Assert.Single(received).Text);
    }

    [Fact]
    public async Task Missing_file_produces_nothing()
    {
        var received = new List<LogLine>();
        using var stop = new CancellationTokenSource();
        await stop.CancelAsync();
        await LogTail.FollowAsync(new PhysicalFileSystem(), Path.Combine(_dir, "nao-existe.log"), new SyncProgress<IReadOnlyList<LogLine>>(received.AddRange), TimeProvider.System, TimeSpan.FromMilliseconds(20), stop.Token);
        Assert.Empty(received);
    }

    [Fact]
    public async Task Progress_file_reports_percentage_and_phase()
    {
        var path = Path.Combine(_dir, "progress.log");
        await File.WriteAllTextAsync(path, "01 Dec 2026, 16:09:51 -03:00, 00:00:01, PC, PHASE, Collecting\n01 Dec 2026, 16:09:52 -03:00, 00:00:02, PC, totalPercentageCompleted, 45\n");

        var updates = new List<ProgressUpdate>();
        using var stop = new CancellationTokenSource();
        await stop.CancelAsync();
        await ProgressLogTail.FollowAsync(new PhysicalFileSystem(), path, new SyncProgress<ProgressUpdate>(updates.Add), TimeProvider.System, TimeSpan.FromMilliseconds(20), stop.Token);

        Assert.Contains(updates, u => u.IsPhase && u.Value == "Collecting");
        Assert.Contains(updates, u => u.Percentage == 45);
    }

    [Theory]
    [InlineData(@"*\Administrador", @"PC01\Administrador", true)]
    [InlineData(@"DOMINIO\*", @"dominio\joao", true)]
    [InlineData(@"*\Administrador", @"PC01\Joao", false)]
    [InlineData("", @"PC01\Joao", false)]
    public void Account_pattern(string pattern, string account, bool expected) => Assert.Equal(expected, AccountPattern.Matches(pattern, account));

    private static async Task WaitUntil(Func<bool> condition)
    {
        for (var i = 0; i < 200 && !condition(); i++) await Task.Delay(20);
        Assert.True(condition());
    }

    /// <summary>IProgress síncrono (o Progress&lt;T&gt; padrão publica no pool e atrasaria as asserções).</summary>
    private sealed class SyncProgress<T>(Action<T> report) : IProgress<T>
    {
        private readonly Lock _gate = new();

        public void Report(T value)
        {
            lock (_gate) report(value);
        }
    }
}

public sealed class XmlLibraryStagingTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("usmtgui-stage-").FullName;

    public void Dispose() => Directory.Delete(_root, recursive: true);

    private const string WithLibrary = """
        <?xml version="1.0" encoding="UTF-8"?>
        <migration urlid="http://www.microsoft.com/migration/1.0/migxmlext/MigApplications">
          <library prefix="MigSysHelper">MigSys.dll</library>
        </migration>
        """;

    [Fact]
    public async Task Xml_outside_binaries_with_library_is_copied_with_the_dll()
    {
        var bin = Directory.CreateDirectory(Path.Combine(_root, "shared", "amd64")).FullName;
        var xmlDir = Directory.CreateDirectory(Path.Combine(_root, "shared", "xml")).FullName;
        await File.WriteAllTextAsync(Path.Combine(bin, "MigSys.dll"), "dll");
        await File.WriteAllTextAsync(Path.Combine(bin, "MigDocs.xml"), WithLibrary);
        await File.WriteAllTextAsync(Path.Combine(xmlDir, "MigApplications.xml"), WithLibrary);
        await File.WriteAllTextAsync(Path.Combine(xmlDir, "MigAppData.xml"), "<migration urlid=\"x\" />");
        var paths = new UsmtGui.Application.Abstractions.UsmtPaths(_root, bin, xmlDir, _root, _root, _root) { ExtraXmlDirectories = [bin] };
        var staging = Path.Combine(_root, "Logs", "PC", "xml");

        var staged = await UsmtGui.Application.Xml.XmlLibraryStaging.StageAsync(
            new PhysicalFileSystem(), paths, ["MigDocs.xml", "MigApplications.xml", "MigAppData.xml"], staging, CancellationToken.None);

        var copy = Assert.Single(staged);
        Assert.Equal("MigApplications.xml", copy.Key);
        Assert.Equal(Path.Combine(staging, "MigApplications.xml"), copy.Value);
        Assert.Equal(WithLibrary, await File.ReadAllTextAsync(copy.Value));
        Assert.True(File.Exists(Path.Combine(staging, "MigSys.dll")));
        Assert.Equal(WithLibrary, await File.ReadAllTextAsync(Path.Combine(xmlDir, "MigApplications.xml")));
    }

    [Fact]
    public void Libraries_are_read() =>
        Assert.Equal(["MigSys.dll"], UsmtGui.Application.Xml.XmlLibraryStaging.ReadLibraries(WithLibrary));
}

public class LogLineTests
{
    [Fact]
    public void Columns_are_split_like_cmtrace()
    {
        var line = UsmtGui.Application.Progress.LogLine.Parse("2026-12-01 16:32:55, Info                  [0x000000]     Leaving MigShutdown method");
        Assert.Equal("2026-12-01 16:32:55, Info", line.Head);
        Assert.Equal("[0x000000]", line.Code);
        Assert.Equal("Leaving MigShutdown method", line.Message.Trim());
        Assert.Equal(UsmtGui.Application.Progress.LogLevel.Info, line.Highlight);
    }

    [Fact]
    public void Info_line_with_error_keyword_is_highlighted_but_not_counted()
    {
        var line = UsmtGui.Application.Progress.LogLine.Parse("2026-12-01 16:32:55, Info [0x000000] * USMT error code 26:");
        Assert.Equal(UsmtGui.Application.Progress.LogLevel.Info, line.Level);
        Assert.Equal(UsmtGui.Application.Progress.LogLevel.Error, line.Highlight);
    }

    [Fact]
    public void Continuation_line_keeps_text()
    {
        var line = UsmtGui.Application.Progress.LogLine.Parse("void __cdecl Mig::Foo");
        Assert.Equal(string.Empty, line.Head);
        Assert.Equal("void __cdecl Mig::Foo", line.Message);
    }
}
