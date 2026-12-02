using UsmtGui.Application.Abstractions;
using UsmtGui.Application.Xml;

namespace UsmtGui.Application.Services;

public sealed class XmlValidationService(IUsmtEnvironment environment, IFileSystem fileSystem)
{
    public async Task<IReadOnlyList<XmlCheckResult>> InspectAsync(IEnumerable<string> files, CancellationToken cancellationToken)
    {
        var results = new List<XmlCheckResult>();
        foreach (var file in files)
        {
            var path = environment.Paths.ResolveXml(file);
            if (!fileSystem.FileExists(path))
            {
                results.Add(new(file, XmlCheckSeverity.Error, $"Arquivo não encontrado: {path}"));
                continue;
            }

            var content = await fileSystem.ReadAllTextAsync(path, cancellationToken).ConfigureAwait(false);
            results.AddRange(MigrationXmlInspector.Inspect(file, content));
        }

        return results;
    }
}
