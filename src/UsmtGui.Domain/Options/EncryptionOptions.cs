namespace UsmtGui.Domain.Options;

/// <summary>
/// Criptografia do store. No ScanState gera /encrypt, no LoadState gera /decrypt.
/// Key e KeyFile são mutuamente exclusivos.
/// </summary>
public sealed record EncryptionOptions
{
    public bool Enabled { get; init; }

    /// <summary>Ex.: AES_256. Nulo usa o padrão do USMT.</summary>
    public string? Strength { get; init; }

    public string? Key { get; init; }

    public string? KeyFile { get; init; }

    public static EncryptionOptions None { get; } = new();
}
