namespace UsmtGui.Domain.Options;

public enum StoreType
{
    /// <summary>Store compactado (padrão do USMT, permite criptografia).</summary>
    Compressed,

    /// <summary>/nocompress: arquivos sem compactação (uso em testes).</summary>
    Uncompressed,

    /// <summary>/hardlink /nocompress: store por hard links no mesmo volume.</summary>
    Hardlink,
}
