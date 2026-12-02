using UsmtGui.Application.Abstractions;
using UsmtGui.Application.Commands;
using UsmtGui.Application.Progress;
using UsmtGui.Application.Validation;
using UsmtGui.Application.Workspace;
using UsmtGui.Application.Xml;
using UsmtGui.Domain.Options;

namespace UsmtGui.Application.Services;

/// <summary>
/// Pedido de LoadState. Os usuários vêm do store (contas da máquina de origem); o /ui usa o SID
/// e o nome DOMINIO\Usuario lido do store só é usado quando o preset desliga o SID no comando.
/// </summary>
public sealed record LoadStateRequest(
    LoadStateOptions Options,
    string StoreName,
    IReadOnlyDictionary<string, string> SelectedAccountsBySid);

/// <summary>Caso de uso: listar o conteúdo de um store e executar o LoadState neste computador.</summary>
public sealed class LoadStateService(
    IUsmtEnvironment environment,
    IProcessRunner processRunner,
    IFileSystem fileSystem,
    TimeProvider timeProvider)
{
    /// <summary>Subpasta de Logs\&lt;store&gt; com os logs do LoadState (o MigLog.xml do ScanState fica intacto).</summary>
    public const string LogSubfolder = "LoadState";

    /// <summary>
    /// Usuários gravados no store: StoreInfo.json (gravado pela GUI no fim do ScanState) ou, para
    /// stores antigos, as linhas "USERTRACK: User selected" do log mais recente do ScanState.
    /// </summary>
    public async Task<StoreContents> GetStoreContentsAsync(string storeName, CancellationToken cancellationToken = default)
    {
        var logDir = Path.Combine(environment.Paths.LogsDirectory, storeName);

        var manifestPath = Path.Combine(logDir, StoreManifest.FileName);
        if (fileSystem.FileExists(manifestPath))
        {
            var json = await fileSystem.ReadAllTextAsync(manifestPath, cancellationToken).ConfigureAwait(false);
            if (StoreManifest.TryParse(json) is { Users.Count: > 0 } manifest)
                return new StoreContents(StoreUsersSource.Manifest, manifest.Users, manifest, manifestPath);
        }

        // Nome com data e hora (yyyyMMdd-HHmmss): a ordem alfabética do sufixo é a cronológica.
        var logs = fileSystem.GetFiles(logDir, "*_ScanState_*.log")
            .Where(f => !Path.GetFileName(f).Contains("_Progress_", StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(StampOf, StringComparer.OrdinalIgnoreCase)
            .ToList();

        foreach (var log in logs)
        {
            var lines = await fileSystem.ReadSharedLinesAsync(log, cancellationToken).ConfigureAwait(false);
            var users = ScanStateLogParser.Parse(lines);
            if (users.Count > 0) return new StoreContents(StoreUsersSource.ScanStateLog, users, null, log);
        }

        return StoreContents.Empty;
    }

    private static string StampOf(string file)
    {
        var name = Path.GetFileName(file);
        var index = name.IndexOf("_ScanState_", StringComparison.OrdinalIgnoreCase);
        return index < 0 ? name : name[index..];
    }

    public UsmtCommand Preview(LoadStateRequest request) => BuildCommand(request, out _);

    public Task<MigrationRunResult> RunAsync(
        LoadStateRequest request,
        IProgress<ProcessOutputLine>? output,
        CancellationToken cancellationToken) =>
        RunAsync(request, new MigrationObserver(output), cancellationToken);

    public async Task<MigrationRunResult> RunAsync(
        LoadStateRequest request,
        MigrationObserver observer,
        CancellationToken cancellationToken)
    {
        var issues = OptionsValidator.Validate(request.Options);
        if (issues.Count > 0) throw new ValidationFailedException(issues);

        // Mesmo cuidado do ScanState: XML com MigSys.dll precisa da DLL ao lado (erro 26 sem ela).
        var logDir = LogDirectory(request.StoreName);
        var staged = await XmlLibraryStaging.StageAsync(
            fileSystem, environment.Paths, request.Options.Common.MigrationXmlFiles, Path.Combine(logDir, "xml"), cancellationToken).ConfigureAwait(false);

        var command = BuildCommand(request, out var context, staged);
        fileSystem.CreateDirectory(Path.GetDirectoryName(context.LogFile)!);

        observer.Started?.Report(new MigrationRunStarted(command, context.LogFile, context.ProgressFile, context.StorePath));

        using var tailStop = new CancellationTokenSource();
        var tail = observer.Progress is { } progress && request.Options.Common.WriteProgressLog && context.ProgressFile is { } progressFile
            ? ProgressLogTail.FollowAsync(fileSystem, progressFile, progress, timeProvider, TimeSpan.FromSeconds(1), tailStop.Token)
            : Task.CompletedTask;
        var logTail = observer.Log is { } log
            ? LogTail.FollowAsync(fileSystem, context.LogFile, log, timeProvider, TimeSpan.FromSeconds(1), tailStop.Token)
            : Task.CompletedTask;

        ProcessResult result;
        try
        {
            result = await processRunner
                .RunAsync(command.Executable, command.ArgumentString, environment.Paths.BaseDirectory, observer.Output, cancellationToken)
                .ConfigureAwait(false);
        }
        finally
        {
            await tailStop.CancelAsync().ConfigureAwait(false);
            await Task.WhenAll(tail, logTail).ConfigureAwait(false);
        }

        return new MigrationRunResult(command, result.ExitCode, result.Duration, context.LogFile);
    }

    public string LogDirectory(string storeName) => Path.Combine(environment.Paths.LogsDirectory, storeName, LogSubfolder);

    private UsmtCommand BuildCommand(LoadStateRequest request, out CommandContext context, IReadOnlyDictionary<string, string>? stagedXml = null)
    {
        var paths = environment.Paths;
        var stamp = timeProvider.GetLocalNow().ToString("yyyyMMdd-HHmmss");
        var logDir = LogDirectory(request.StoreName);

        context = new CommandContext
        {
            StorePath = Path.Combine(paths.StoreRootDirectory, request.StoreName),
            LogFile = Path.Combine(logDir, $"{environment.ComputerName}_LoadState_{stamp}.log"),
            ProgressFile = Path.Combine(logDir, $"{environment.ComputerName}_LoadState_Progress_{stamp}.log"),
            ResolvedAccounts = request.SelectedAccountsBySid,
            ResolveXml = file => stagedXml is not null && stagedXml.TryGetValue(Path.GetFileName(file), out var copy) ? copy : paths.ResolveXml(file),
        };

        return UsmtCommandBuilder.BuildLoadState(paths.LoadStateExe, request.Options, context);
    }
}
