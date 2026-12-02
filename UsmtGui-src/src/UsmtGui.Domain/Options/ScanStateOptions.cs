namespace UsmtGui.Domain.Options;

public sealed record ScanStateOptions
{
    public CommonOptions Common { get; init; } = new();

    /// <summary>/o: sobrescreve dados existentes no store.</summary>
    public bool Overwrite { get; init; } = true;

    /// <summary>/localonly: só unidades fixas locais.</summary>
    public bool LocalOnly { get; init; } = true;

    /// <summary>/vsc: usa shadow copy para arquivos em uso. Incompatível com hardlink.</summary>
    public bool UseVolumeShadowCopy { get; init; }

    public EfsMode Efs { get; init; } = EfsMode.Abort;

    /// <summary>/apps</summary>
    public bool ScanApps { get; init; }

    /// <summary>/listfiles: gera lista de arquivos incluídos.</summary>
    public bool ListFiles { get; init; }

    /// <summary>/p: gera estimativa de tamanho do store.</summary>
    public bool EstimateSize { get; init; }

    /// <summary>/tel:off: desliga a telemetria do USMT.</summary>
    public bool DisableTelemetry { get; init; } = true;

    /// <summary>Gera e aplica o UncondExclude.xml com os itens da raiz escolhidos.</summary>
    public bool UseRootExclusions { get; init; } = true;

    /// <summary>
    /// XML de exclusões do técnico usado como modelo. Quando a geração em runtime está ligada,
    /// ele sai da lista de /i e entra a versão gerada (modelo + itens da raiz escolhidos).
    /// </summary>
    public string UncondExcludeTemplate { get; init; } = "MigUncondExclude.xml";
}
