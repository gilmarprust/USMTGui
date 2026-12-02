using UsmtGui.Application.Abstractions;

namespace UsmtGui.Application.Workspace;

/// <summary>
/// Pastas de trabalho da estrutura portable que o app cria ao abrir, se faltarem:
/// STORE (uma subpasta por computador), Logs e a pasta de configuração (presets e estado).
/// Os binários do USMT (shared\amd64) ficam a cargo do assistente e os XMLs vêm do repositório.
/// </summary>
public static class WorkspaceFolders
{
    public static IReadOnlyList<string> Required(UsmtPaths paths) =>
        new[] { paths.StoreRootDirectory, paths.LogsDirectory, paths.ConfigDirectory }
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();

    /// <summary>
    /// Cria as pastas que faltarem. Não lança: uma pasta somente leitura ou um disco cheio
    /// não pode impedir o app de abrir. Devolve as pastas que não puderam ser criadas, com o motivo.
    /// </summary>
    public static IReadOnlyList<string> Ensure(UsmtPaths paths, IFileSystem fileSystem)
    {
        var failures = new List<string>();
        foreach (var folder in Required(paths))
        {
            try
            {
                fileSystem.CreateDirectory(folder);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException)
            {
                failures.Add($"{folder}: {ex.Message}");
            }
        }

        return failures;
    }
}
