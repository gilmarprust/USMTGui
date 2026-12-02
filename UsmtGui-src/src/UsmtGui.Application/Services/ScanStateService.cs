using UsmtGui.Application.Abstractions;
using UsmtGui.Application.Commands;
using UsmtGui.Application.Progress;
using UsmtGui.Application.Validation;
using UsmtGui.Application.Workspace;
using UsmtGui.Application.Xml;
using UsmtGui.Domain.Migration;
using UsmtGui.Domain.Options;

namespace UsmtGui.Application.Services;

public sealed record ScanStateRequest(
    ScanStateOptions Options,
    string StoreName,
    IReadOnlyList<RootItem> RootExclusions,
    IReadOnlyDictionary<string, string>? KnownAccounts = null,
    string? PresetName = null);

/// <summary>Caso de uso: preparar (UncondExclude, contas) e executar o ScanState.</summary>
public sealed class ScanStateService(
    IUsmtEnvironment environment,
    IAccountResolver accountResolver,
    IProcessRunner processRunner,
    IFileSystem fileSystem,
    TimeProvider timeProvider)
{
    public const string GeneratedExcludeFileName = "UncondExclude.xml";

    /// <summary>Carrega o modelo de exclusões do técnico (ou um modelo vazio se não existir).</summary>
    public async Task<UncondExcludeTemplate> LoadExcludeTemplateAsync(ScanStateOptions options, CancellationToken cancellationToken)
    {
        var path = environment.Paths.ResolveXml(options.UncondExcludeTemplate);
        if (!fileSystem.FileExists(path)) return UncondExcludeTemplate.Empty();

        var xml = await fileSystem.ReadAllTextAsync(path, cancellationToken).ConfigureAwait(false);
        return UncondExcludeTemplate.Parse(xml);
    }

    /// <summary>Monta o comando sem executar (usado na prévia da tela).</summary>
    public UsmtCommand Preview(ScanStateRequest request) => BuildCommand(request, out _, out _);

    public Task<MigrationRunResult> RunAsync(
        ScanStateRequest request,
        IProgress<ProcessOutputLine>? output,
        CancellationToken cancellationToken) =>
        RunAsync(request, new MigrationObserver(output), cancellationToken);

    public async Task<MigrationRunResult> RunAsync(
        ScanStateRequest request,
        MigrationObserver observer,
        CancellationToken cancellationToken)
    {
        var issues = OptionsValidator.Validate(request.Options);
        if (issues.Count > 0) throw new ValidationFailedException(issues);

        // XMLs fora da pasta dos binários que usam MigSys.dll: cópia + DLL numa pasta da execução.
        var logDir = Path.Combine(environment.Paths.LogsDirectory, request.StoreName);
        var staged = await XmlLibraryStaging.StageAsync(
            fileSystem, environment.Paths, request.Options.Common.MigrationXmlFiles, Path.Combine(logDir, "xml"), cancellationToken).ConfigureAwait(false);

        var command = BuildCommand(request, out var context, out var options, staged);
        fileSystem.CreateDirectory(context.StorePath);
        fileSystem.CreateDirectory(Path.GetDirectoryName(context.LogFile)!);

        if (context.GeneratedExcludeXml is { } excludePath)
        {
            var template = await LoadExcludeTemplateAsync(options, cancellationToken).ConfigureAwait(false);
            await fileSystem.WriteAllTextAsync(excludePath, template.Render(request.RootExclusions), cancellationToken).ConfigureAwait(false);
        }

        observer.Started?.Report(new MigrationRunStarted(command, context.LogFile, context.ProgressFile, context.StorePath));

        // O /progress é lido em paralelo; para depois que o processo termina (com uma leitura final).
        using var tailStop = new CancellationTokenSource();
        var tail = observer.Progress is { } progress && options.Common.WriteProgressLog && context.ProgressFile is { } progressFile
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

        var run = new MigrationRunResult(command, result.ExitCode, result.Duration, context.LogFile);
        if (run.Succeeded)
        {
            await WriteManifestAsync(request, options, context, run, logDir).ConfigureAwait(false);
        }

        return run;
    }

    /// <summary>
    /// StoreInfo.json: quem foi gravado no store (lido do log do USMT), para o LoadState listar os usuários.
    /// Falhar aqui não invalida o ScanState: o LoadState ainda consegue ler o próprio log.
    /// </summary>
    private async Task WriteManifestAsync(ScanStateRequest request, ScanStateOptions options, CommandContext context, MigrationRunResult run, string logDir)
    {
        try
        {
            var users = ScanStateLogParser.Parse(await fileSystem.ReadSharedLinesAsync(context.LogFile).ConfigureAwait(false));
            if (users.Count == 0 && options.Common.Users.Mode == UserSelectionMode.Selected)
            {
                users = options.Common.Users.IncludedSids
                    .Select(sid => new StoreUser(sid, context.ResolvedAccounts.GetValueOrDefault(sid) ?? request.KnownAccounts?.GetValueOrDefault(sid), null))
                    .ToList();
            }

            var manifest = new StoreManifest
            {
                ComputerName = environment.ComputerName,
                CreatedAt = timeProvider.GetLocalNow(),
                PresetName = request.PresetName,
                ExitCode = run.ExitCode,
                Encrypted = options.Common.Encryption.Enabled,
                Users = users,
            };
            await fileSystem.WriteAllTextAsync(Path.Combine(logDir, StoreManifest.FileName), manifest.Serialize()).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
        }
    }

    private UsmtCommand BuildCommand(
        ScanStateRequest request,
        out CommandContext context,
        out ScanStateOptions options,
        IReadOnlyDictionary<string, string>? stagedXml = null)
    {
        var paths = environment.Paths;
        var stamp = timeProvider.GetLocalNow().ToString("yyyyMMdd-HHmmss");
        var logDir = Path.Combine(paths.LogsDirectory, request.StoreName);
        options = request.Options;

        string? generatedExclude = null;
        if (options.UseRootExclusions)
        {
            // O modelo sai do /i e entra a versão gerada (modelo + raiz escolhida pelo técnico).
            var template = options.UncondExcludeTemplate;
            options = options with
            {
                Common = options.Common with
                {
                    MigrationXmlFiles = options.Common.MigrationXmlFiles
                        .Where(f => !string.Equals(Path.GetFileName(f), template, StringComparison.OrdinalIgnoreCase))
                        .ToList(),
                },
            };
            generatedExclude = Path.Combine(logDir, GeneratedExcludeFileName);
        }

        context = new CommandContext
        {
            StorePath = Path.Combine(paths.StoreRootDirectory, request.StoreName),
            LogFile = Path.Combine(logDir, $"{environment.ComputerName}_ScanState_{stamp}.log"),
            ProgressFile = Path.Combine(logDir, $"{environment.ComputerName}_ScanState_Progress_{stamp}.log"),
            ListFilesPath = Path.Combine(logDir, $"{environment.ComputerName}_ScanState_Files_{stamp}.txt"),
            EstimatePath = Path.Combine(logDir, $"{environment.ComputerName}_ScanState_Estimate_{stamp}.xml"),
            GeneratedExcludeXml = generatedExclude,
            ResolvedAccounts = ResolveAccounts(options.Common.Users, request.KnownAccounts),
            ResolveXml = file => stagedXml is not null && stagedXml.TryGetValue(Path.GetFileName(file), out var copy) ? copy : paths.ResolveXml(file),
        };

        return UsmtCommandBuilder.BuildScanState(paths.ScanStateExe, options, context);
    }

    private Dictionary<string, string> ResolveAccounts(UserSelection users, IReadOnlyDictionary<string, string>? known)
    {
        var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        if (users.Mode != UserSelectionMode.Selected || users.UseSidInCommand) return map;

        foreach (var sid in users.IncludedSids)
        {
            if (known is not null && known.TryGetValue(sid, out var knownAccount))
            {
                map[sid] = knownAccount;
                continue;
            }

            map[sid] = accountResolver.TryResolve(sid)
                ?? throw new InvalidOperationException(
                    $"Não foi possível converter o SID {sid} em DOMINIO\\Usuario. Verifique se a máquina alcança o domínio.");
        }

        return map;
    }
}
