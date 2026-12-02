namespace UsmtGui.Application.Workspace;

/// <summary>Pasta de um computador dentro de STORE.</summary>
public sealed record StoreInfo(
    string Name,
    string FullPath,
    long SizeBytes,
    DateTimeOffset LastModified,
    bool HasMigrationData);

public sealed record LogFileInfo(
    string Name,
    string RelativePath,
    string FullPath,
    long SizeBytes,
    DateTimeOffset LastModified);

public enum XmlFileKind
{
    /// <summary>MigApp.xml, MigDocs.xml e MigUser.xml do ADK.</summary>
    Standard,

    /// <summary>XMLs de regras criados pelo técnico (ex.: MigApplications.xml).</summary>
    Custom,

    /// <summary>Config.xml e variações geradas por /genconfig.</summary>
    Config,
}

public sealed record XmlFileInfo(
    string Name,
    string FullPath,
    long SizeBytes,
    DateTimeOffset LastModified,
    XmlFileKind Kind);

public sealed record DriveSpaceInfo(string Name, string? Label, long TotalBytes, long FreeBytes)
{
    public long UsedBytes => TotalBytes - FreeBytes;

    public double UsedPercent => TotalBytes <= 0 ? 0 : UsedBytes * 100d / TotalBytes;
}

public enum MigrationKind
{
    ScanState,
    LoadState,
}

public sealed record RunSummary(
    MigrationKind Kind,
    DateTimeOffset StartedAt,
    TimeSpan Duration,
    int ExitCode,
    string StoreName,
    string ComputerName,
    string LogFile);

public sealed record AppState
{
    public string? ActivePreset { get; init; }

    public RunSummary? LastScanState { get; init; }

    public RunSummary? LastLoadState { get; init; }
}

/// <summary>Classifica os XMLs da pasta de binários.</summary>
public static class XmlFileClassifier
{
    private static readonly HashSet<string> StandardFiles = new(StringComparer.OrdinalIgnoreCase)
    {
        "MigApp.xml", "MigDocs.xml", "MigUser.xml",
    };

    /// <summary>Arquivos que não são regras de migração (gerados pelo USMT ou esquema).</summary>
    private static readonly HashSet<string> IgnoredFiles = new(StringComparer.OrdinalIgnoreCase)
    {
        "MigLog.xml",
    };

    /// <summary>Rótulo exibido na UI: "Original" (Microsoft/ADK) ou "Personalizado".</summary>
    public static string Label(XmlFileKind kind) => kind switch
    {
        XmlFileKind.Standard => "Original",
        XmlFileKind.Custom => "Personalizado",
        _ => "Config",
    };

    /// <summary>XML personalizado com regras de aplicativos (substitui o MigApp.xml original).</summary>
    public static bool IsCustomApplicationsXml(string fileName) =>
        Classify(fileName) == XmlFileKind.Custom
        && fileName.Contains("App", StringComparison.OrdinalIgnoreCase)
        && !fileName.Contains("AppData", StringComparison.OrdinalIgnoreCase);

    public static XmlFileKind? Classify(string fileName)
    {
        if (!fileName.EndsWith(".xml", StringComparison.OrdinalIgnoreCase) || IgnoredFiles.Contains(fileName)) return null;
        if (StandardFiles.Contains(fileName)) return XmlFileKind.Standard;
        if (fileName.StartsWith("Config", StringComparison.OrdinalIgnoreCase)) return XmlFileKind.Config;
        return XmlFileKind.Custom;
    }
}
