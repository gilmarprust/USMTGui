using System.Xml;
using System.Xml.Linq;
using UsmtGui.Application.Abstractions;

namespace UsmtGui.Application.Xml;

/// <summary>
/// XMLs com &lt;library&gt; (ex.: MigSysHelper → MigSys.dll) fazem o USMT carregar a DLL a partir
/// da pasta do próprio XML. Quando o XML fica fora da pasta dos binários (shared\xml), a DLL não
/// é encontrada (erro 26). Aqui uma cópia do XML, sem nenhuma alteração, vai para uma pasta da
/// execução junto com a DLL dos binários. Os arquivos do técnico não são tocados.
/// </summary>
public static class XmlLibraryStaging
{
    public static IReadOnlyList<string> ReadLibraries(string xml)
    {
        try
        {
            return XDocument.Parse(xml).Descendants()
                .Where(e => e.Name.LocalName.Equals("library", StringComparison.OrdinalIgnoreCase))
                .Select(e => e.Value.Trim())
                .Where(v => v.Length > 0)
                .ToList();
        }
        catch (XmlException)
        {
            return [];
        }
    }

    /// <summary>Devolve nome do XML → caminho da cópia preparada, só para os que precisam.</summary>
    public static async Task<IReadOnlyDictionary<string, string>> StageAsync(
        IFileSystem fileSystem,
        UsmtPaths paths,
        IEnumerable<string> xmlFiles,
        string stagingDirectory,
        CancellationToken cancellationToken)
    {
        var staged = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var file in xmlFiles.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            var path = paths.ResolveXml(file);
            var directory = Path.GetDirectoryName(path);
            if (directory is null || !fileSystem.FileExists(path)) continue;
            if (SameDirectory(directory, paths.BinariesDirectory)) continue;

            var xml = await fileSystem.ReadAllTextAsync(path, cancellationToken).ConfigureAwait(false);
            var missing = ReadLibraries(xml)
                .Where(lib => !Path.IsPathRooted(lib)
                              && !fileSystem.FileExists(Path.Combine(directory, lib))
                              && fileSystem.FileExists(Path.Combine(paths.BinariesDirectory, lib)))
                .ToList();
            if (missing.Count == 0) continue;

            fileSystem.CreateDirectory(stagingDirectory);
            var target = Path.Combine(stagingDirectory, Path.GetFileName(path));
            fileSystem.CopyFile(path, target, overwrite: true);
            foreach (var lib in missing)
                fileSystem.CopyFile(Path.Combine(paths.BinariesDirectory, lib), Path.Combine(stagingDirectory, lib), overwrite: true);

            staged[Path.GetFileName(file)] = target;
        }

        return staged;
    }

    private static bool SameDirectory(string a, string b) =>
        string.Equals(Path.TrimEndingDirectorySeparator(Path.GetFullPath(a)), Path.TrimEndingDirectorySeparator(Path.GetFullPath(b)), StringComparison.OrdinalIgnoreCase);
}
