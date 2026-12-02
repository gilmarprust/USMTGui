using UsmtGui.Application.Abstractions;

namespace UsmtGui.Application.Workspace;

/// <summary>Procura o CMTrace.exe nas pastas do HD (shared, Logs, raiz e binários).</summary>
public static class CmTraceLocator
{
    public const string FileName = "CMTrace.exe";

    public static IEnumerable<string> Candidates(UsmtPaths paths)
    {
        var shared = Path.GetDirectoryName(Path.TrimEndingDirectorySeparator(paths.BinariesDirectory));
        if (shared is not null) yield return Path.Combine(shared, FileName);
        yield return Path.Combine(paths.LogsDirectory, FileName);
        yield return Path.Combine(paths.BaseDirectory, FileName);
        yield return Path.Combine(paths.BinariesDirectory, FileName);
    }

    public static string? Find(UsmtPaths paths) => Candidates(paths).FirstOrDefault(File.Exists);
}
