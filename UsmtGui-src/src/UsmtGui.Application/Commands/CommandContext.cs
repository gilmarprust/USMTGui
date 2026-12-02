namespace UsmtGui.Application.Commands;

/// <summary>Dados de execução que não fazem parte do preset (caminhos e contas resolvidas).</summary>
public sealed record CommandContext
{
    public required string StorePath { get; init; }

    public required string LogFile { get; init; }

    public string? ProgressFile { get; init; }

    /// <summary>UncondExclude.xml gerado em runtime (só ScanState).</summary>
    public string? GeneratedExcludeXml { get; init; }

    /// <summary>/listfiles e /p (só ScanState).</summary>
    public string? ListFilesPath { get; init; }

    public string? EstimatePath { get; init; }

    /// <summary>SID → DOMINIO\Usuario dos usuários selecionados.</summary>
    public IReadOnlyDictionary<string, string> ResolvedAccounts { get; init; } = new Dictionary<string, string>();

    /// <summary>Resolve nomes relativos de /i e /config.</summary>
    public required Func<string, string> ResolveXml { get; init; }
}
