using UsmtGui.Application.Abstractions;
using UsmtGui.Application.Commands;
using UsmtGui.Application.Xml;
using UsmtGui.Domain.Migration;
using UsmtGui.Domain.Options;

namespace UsmtGui.Application.Services;

/// <summary>Gera o Config.xml com "scanstate /genconfig" e permite editar os componentes.</summary>
public sealed class ConfigXmlService(
    IUsmtEnvironment environment,
    IProcessRunner processRunner,
    IFileSystem fileSystem,
    TimeProvider timeProvider)
{
    public async Task<ConfigXmlDocument> GenerateAsync(
        string fileName,
        CommonOptions common,
        bool overwrite,
        IProgress<ProcessOutputLine>? output,
        CancellationToken cancellationToken)
    {
        var paths = environment.Paths;
        var configPath = paths.ResolveXml(fileName);
        var stamp = timeProvider.GetLocalNow().ToString("yyyyMMdd-HHmmss");
        fileSystem.CreateDirectory(paths.LogsDirectory);

        var context = new CommandContext
        {
            StorePath = string.Empty,
            LogFile = Path.Combine(paths.LogsDirectory, $"genconfig-{stamp}.log"),
            ResolveXml = paths.ResolveXml,
        };

        // Sem /o o ScanState falha se o arquivo já existir; a UI pergunta ao técnico antes de sobrescrever.
        var command = UsmtCommandBuilder.BuildGenConfig(paths.ScanStateExe, configPath, common, context, overwrite);
        var result = await processRunner
            .RunAsync(command.Executable, command.ArgumentString, paths.BaseDirectory, output, cancellationToken)
            .ConfigureAwait(false);

        if (!UsmtExitCode.IsSuccess(result.ExitCode))
        {
            throw new InvalidOperationException($"Falha ao gerar o Config.xml: {UsmtExitCode.Describe(result.ExitCode)}");
        }

        return await LoadAsync(fileName, cancellationToken).ConfigureAwait(false);
    }

    public async Task<ConfigXmlDocument> LoadAsync(string fileName, CancellationToken cancellationToken)
    {
        var xml = await fileSystem.ReadAllTextAsync(environment.Paths.ResolveXml(fileName), cancellationToken).ConfigureAwait(false);
        return ConfigXmlDocument.Parse(xml);
    }

    public Task SaveAsync(string fileName, ConfigXmlDocument document, CancellationToken cancellationToken) =>
        fileSystem.WriteAllTextAsync(environment.Paths.ResolveXml(fileName), document.ToString(), cancellationToken);
}
