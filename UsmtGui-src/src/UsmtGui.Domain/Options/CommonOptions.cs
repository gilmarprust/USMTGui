namespace UsmtGui.Domain.Options;

/// <summary>Opções que valem tanto para o ScanState quanto para o LoadState.</summary>
public sealed record CommonOptions
{
    /// <summary>Arquivos de regras (/i). Caminhos relativos são resolvidos na pasta de XMLs.</summary>
    public IReadOnlyList<string> MigrationXmlFiles { get; init; } = [];

    /// <summary>/config</summary>
    public string? ConfigFile { get; init; }

    public VerbosityLevel Verbosity { get; init; } = VerbosityLevel.All;

    /// <summary>/c</summary>
    public bool ContinueOnError { get; init; } = true;

    /// <summary>/r (padrão do USMT: 3)</summary>
    public int? RetryCount { get; init; }

    /// <summary>/w (padrão do USMT: 1)</summary>
    public int? RetryWaitSeconds { get; init; }

    public StoreType StoreType { get; init; } = StoreType.Compressed;

    public EncryptionOptions Encryption { get; init; } = EncryptionOptions.None;

    public UserSelection Users { get; init; } = new();

    /// <summary>Gera /progress além do /l.</summary>
    public bool WriteProgressLog { get; init; } = true;

    /// <summary>Texto livre adicionado ao final do comando (avançado).</summary>
    public string? AdditionalArguments { get; init; }
}
