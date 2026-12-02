namespace UsmtGui.Application.Abstractions;

/// <summary>
/// Pastas usadas pela aplicação. Tudo fica dentro da pasta da aplicação (HD externo),
/// por isso os caminhos são calculados a partir do executável e não fixos em C:\.
/// </summary>
public sealed record UsmtPaths(
    string BaseDirectory,
    string BinariesDirectory,
    string XmlDirectory,
    string StoreRootDirectory,
    string LogsDirectory,
    string ConfigDirectory)
{
    public string ScanStateExe => Path.Combine(BinariesDirectory, "scanstate.exe");

    public string LoadStateExe => Path.Combine(BinariesDirectory, "loadstate.exe");

    public string UsmtUtilsExe => Path.Combine(BinariesDirectory, "usmtutils.exe");

    /// <summary>
    /// Outras pastas onde procurar XMLs (ex.: os XMLs padrão do ADK ficam junto dos binários,
    /// e os personalizados em shared\xml). A pasta principal é <see cref="XmlDirectory"/>.
    /// </summary>
    public IReadOnlyList<string> ExtraXmlDirectories { get; init; } = [];

    /// <summary>Pasta principal seguida das extras, sem repetição.</summary>
    public IEnumerable<string> XmlSearchDirectories =>
        ExtraXmlDirectories.Prepend(XmlDirectory).Distinct(StringComparer.OrdinalIgnoreCase);

    /// <summary>Resolve um XML pelo nome: primeira pasta onde ele existe; senão, a pasta principal.</summary>
    public string ResolveXml(string file)
    {
        if (Path.IsPathRooted(file)) return file;

        foreach (var directory in XmlSearchDirectories)
        {
            var candidate = Path.Combine(directory, file);
            if (File.Exists(candidate)) return candidate;
        }

        return Path.Combine(XmlDirectory, file);
    }
}
