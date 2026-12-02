namespace UsmtGui.Domain.Options;

/// <summary>Tratamento de arquivos EFS (/efs). Abort é o padrão do USMT.</summary>
public enum EfsMode
{
    Abort,
    Skip,
    DecryptCopy,
    CopyRaw,
    Hardlink,
}
