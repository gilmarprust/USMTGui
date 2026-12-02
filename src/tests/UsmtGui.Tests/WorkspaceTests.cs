using UsmtGui.Application.Abstractions;
using UsmtGui.Application.Services;
using UsmtGui.Application.Workspace;
using UsmtGui.Domain.Migration;
using UsmtGui.Domain.Options;
using UsmtGui.Domain.Users;
using UsmtGui.Infrastructure.Persistence;

namespace UsmtGui.Tests;

public sealed class WorkspaceTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("usmtgui-").FullName;

    public void Dispose() => Directory.Delete(_root, recursive: true);

    [Theory]
    [InlineData("MigApp.xml", XmlFileKind.Standard)]
    [InlineData("migdocs.xml", XmlFileKind.Standard)]
    [InlineData("MigApplications.xml", XmlFileKind.Custom)]
    [InlineData("MigUncondExclude.xml", XmlFileKind.Custom)]
    [InlineData("Config.xml", XmlFileKind.Config)]
    [InlineData("Config_AppsOnly.xml", XmlFileKind.Config)]
    public void Classifies_xml_files(string name, XmlFileKind expected) =>
        Assert.Equal(expected, XmlFileClassifier.Classify(name));

    [Theory]
    [InlineData("MigLog.xml")]
    [InlineData("MigXML.xsd")]
    [InlineData("scanstate.exe")]
    public void Ignores_non_rule_files(string name) => Assert.Null(XmlFileClassifier.Classify(name));

    [Fact]
    public async Task Catalog_lists_stores_logs_and_xmls()
    {
        var env = new FakeEnvironment(_root);
        Write(@"STORE/PC01/USMT/USMT.MIG", 100);
        Write(@"STORE/PC02/vazio.txt", 10);
        Write(@"Logs/PC01/PC01_ScanState_20261201.log", 50);
        Write(@"Logs/CMTrace.exe", 5);
        Write(@"amd64/MigDocs.xml", 1);
        Write(@"amd64/MigAppData.xml", 1);
        Write(@"amd64/Config.xml", 1);
        Write(@"amd64/MigLog.xml", 1);

        var catalog = new WorkspaceCatalog(env);
        var stores = await catalog.GetStoresAsync();
        var logs = await catalog.GetLogsAsync();
        var xmls = await catalog.GetXmlFilesAsync();

        Assert.Equal(["PC01", "PC02"], stores.Select(s => s.Name).Order());
        Assert.True(stores.Single(s => s.Name == "PC01").HasMigrationData);
        Assert.Equal(100, stores.Single(s => s.Name == "PC01").SizeBytes);
        Assert.False(stores.Single(s => s.Name == "PC02").HasMigrationData);

        var log = Assert.Single(logs);
        Assert.Equal(Path.Combine("PC01", "PC01_ScanState_20261201.log"), log.RelativePath);

        Assert.Equal(["MigDocs.xml", "MigAppData.xml", "Config.xml"], xmls.Select(x => x.Name));
    }

    [Fact]
    public async Task App_state_round_trips_and_survives_corruption()
    {
        var env = new FakeEnvironment(_root);
        var store = new JsonAppStateStore(env);
        Assert.Null((await store.LoadAsync()).ActivePreset);

        var run = new RunSummary(MigrationKind.ScanState, DateTimeOffset.Now, TimeSpan.FromMinutes(3), 0, "PC01", "PC01", "log");
        await store.SaveAsync(new AppState { ActivePreset = "Somente apps", LastScanState = run });
        var loaded = await store.LoadAsync();
        Assert.Equal("Somente apps", loaded.ActivePreset);
        Assert.Equal(run, loaded.LastScanState);

        await File.WriteAllTextAsync(Path.Combine(env.Paths.ConfigDirectory, "state.json"), "{ quebrado");
        Assert.NotNull(await store.LoadAsync());
    }

    [Fact]
    public void Preview_uses_known_accounts_instead_of_resolver()
    {
        var env = new FakeEnvironment(_root);
        var service = new ScanStateService(env, new NoResolver(), new NoRunner(), new PhysicalFileSystem(), TimeProvider.System);
        var options = new ScanStateOptions
        {
            UseRootExclusions = false,
            Common = new CommonOptions
            {
                MigrationXmlFiles = ["MigDocs.xml"],
                Users = new UserSelection { IncludedSids = ["<SID>"], UseSidInCommand = false },
            },
        };

        var command = service.Preview(new ScanStateRequest(options, "PC01", [], new Dictionary<string, string> { ["<SID>"] = @"DOMINIO\Usuario" }));

        Assert.Contains(@"/ui:DOMINIO\Usuario", command.DisplayString);
    }

    private const string ScanLog = """
        2026-12-02 11:51:26, Info                  [0x0803af] Name: scanner, Domain: DFS, Profile: C:\Users\scanner, SidString: S-1-5-21-9-1943, ID: USER00000001, IsAdmin: 0
        2026-12-02 11:51:26, Info                  [0x0803af] Name: D0489FF, Domain: DFS, Profile: C:\Users\D0489FF, SidString: S-1-5-21-9-19106, ID: USER00000000, IsAdmin: 0
        2026-12-02 11:51:26, Info                  [0x0803af] Name: Dellys, Domain: PC01, Profile: (NULL), SidString: S-1-5-21-7-1003, ID: USER00000008, IsAdmin: 1
        2026-12-02 11:51:57, Info                  [0x000000]     USERTRACK: User selected: S-1-5-21-9-19106 (DFS\D0489FF)
        2026-12-02 11:51:57, Info                  [0x000000]     USERTRACK: User selected: S-1-5-21-9-19106 (DFS\D0489FF)

        """;

    [Fact]
    public void Scan_log_parser_returns_only_selected_users()
    {
        var users = ScanStateLogParser.Parse(ScanLog.Split('\n'));

        var user = Assert.Single(users);
        Assert.Equal("S-1-5-21-9-19106", user.Sid);
        Assert.Equal(@"DFS\D0489FF", user.Account);
        Assert.Equal(@"C:\Users\D0489FF", user.ProfilePath);
        Assert.Equal("DFS", user.Domain);
        Assert.Equal("D0489FF", user.UserName);
    }

    [Fact]
    public async Task Store_contents_prefer_manifest_then_latest_scan_log()
    {
        var env = new FakeEnvironment(_root);
        var service = new LoadStateService(env, new NoRunner(), new PhysicalFileSystem(), TimeProvider.System);
        var logs = Path.Combine(env.Paths.LogsDirectory, "PC01");
        Directory.CreateDirectory(logs);

        Assert.Equal(StoreUsersSource.Unknown, (await service.GetStoreContentsAsync("PC01")).Source);

        await File.WriteAllTextAsync(Path.Combine(logs, "PC01_ScanState_20261201-100000.log"), "nada\n");
        await File.WriteAllTextAsync(Path.Combine(logs, "PC01_ScanState_20261202-115126.log"), ScanLog);
        await File.WriteAllTextAsync(Path.Combine(logs, "PC01_ScanState_Progress_20261202-115126.log"), "x\n");
        var fromLog = await service.GetStoreContentsAsync("PC01");
        Assert.Equal(StoreUsersSource.ScanStateLog, fromLog.Source);
        Assert.Equal(["S-1-5-21-9-19106"], fromLog.Users.Select(u => u.Sid));

        var manifest = new StoreManifest
        {
            ComputerName = "PC01",
            Encrypted = true,
            Users = [new StoreUser("S-1-5-21-9-1", @"DFS\Outro", @"C:\Users\Outro")],
        };
        await File.WriteAllTextAsync(Path.Combine(logs, StoreManifest.FileName), manifest.Serialize());
        var fromManifest = await service.GetStoreContentsAsync("PC01");
        Assert.Equal(StoreUsersSource.Manifest, fromManifest.Source);
        Assert.True(fromManifest.Manifest!.Encrypted);
        Assert.Equal(@"DFS\Outro", Assert.Single(fromManifest.Users).Account);
    }

    [Fact]
    public void LoadState_preview_uses_sid_and_separate_log_folder()
    {
        var env = new FakeEnvironment(_root);
        var service = new LoadStateService(env, new NoRunner(), new PhysicalFileSystem(), TimeProvider.System);
        var options = new LoadStateOptions
        {
            Common = new CommonOptions
            {
                MigrationXmlFiles = ["MigDocs.xml"],
                Users = new UserSelection { IncludedSids = ["S-1-5-21-9-19106"] },
            },
            CreateLocalAccounts = false,
            EnableLocalAccounts = false,
            MoveUsers = [new AccountMapping(@"DFS\D0489FF", @"DFS\Novo")],
        };

        var command = service.Preview(new LoadStateRequest(options, "PC02", new Dictionary<string, string>()));

        Assert.Contains("/ue:* /ui:S-1-5-21-9-19106", command.ArgumentString);
        Assert.Contains(@"/mu:DFS\D0489FF:DFS\Novo", command.ArgumentString);
        Assert.Contains(Path.Combine(env.Paths.LogsDirectory, "PC02", LoadStateService.LogSubfolder, "PC01_LoadState_"), command.ArgumentString);
        Assert.StartsWith(Path.Combine(env.Paths.StoreRootDirectory, "PC02"), command.ArgumentString);
    }

    private void Write(string relative, int bytes)
    {
        var path = Path.Combine(_root, relative);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllBytes(path, new byte[bytes]);
    }

    [Fact]
    public void Creates_missing_workspace_folders_on_startup()
    {
        var env = new FakeEnvironment(_root);
        Directory.CreateDirectory(env.Paths.LogsDirectory); // já existe: não pode falhar

        var failures = WorkspaceFolders.Ensure(env.Paths, new PhysicalFileSystem());

        Assert.Empty(failures);
        Assert.True(Directory.Exists(env.Paths.StoreRootDirectory));
        Assert.True(Directory.Exists(env.Paths.LogsDirectory));
        Assert.True(Directory.Exists(env.Paths.ConfigDirectory));
        Assert.False(Directory.Exists(env.Paths.BinariesDirectory));
    }

    [Fact]
    public void Reports_folders_it_cannot_create_instead_of_throwing()
    {
        var env = new FakeEnvironment(_root);
        File.WriteAllText(Path.Combine(_root, "STORE"), "arquivo no lugar da pasta");

        var failures = WorkspaceFolders.Ensure(env.Paths, new PhysicalFileSystem());

        Assert.Contains(failures, f => f.StartsWith(env.Paths.StoreRootDirectory));
        Assert.True(Directory.Exists(env.Paths.LogsDirectory));
    }

    private sealed class FakeEnvironment(string root) : IUsmtEnvironment
    {
        public UsmtPaths Paths { get; } = new(root, Path.Combine(root, "amd64"), Path.Combine(root, "amd64"),
            Path.Combine(root, "STORE"), Path.Combine(root, "Logs"), Path.Combine(root, "Config"));

        public string Architecture => "amd64";

        public bool IsElevated => true;

        public bool BinariesFound => true;

        public string ComputerName => "PC01";

        public string CurrentUser => @"DOMINIO\tecnico";

        public string? UsmtVersion => "10.0.26100.1";
    }

    private sealed class NoResolver : IAccountResolver
    {
        public string? TryResolve(string sid) => null;
    }

    private sealed class NoRunner : IProcessRunner
    {
        public Task<ProcessResult> RunAsync(string fileName, string arguments, string workingDirectory, IProgress<ProcessOutputLine>? output, CancellationToken cancellationToken) =>
            throw new NotSupportedException();
    }
}
