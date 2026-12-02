namespace UsmtGui.Infrastructure.Environment;

/// <summary>
/// UsmtGui.settings.json, ao lado do executável. Caminhos relativos são resolvidos
/// a partir da pasta da aplicação para funcionar em qualquer letra de unidade.
/// </summary>
public sealed record AppSettings
{
    public const string FileName = "UsmtGui.settings.json";

    /// <summary>Pasta dos binários. Vazio = detectar automaticamente pela arquitetura.</summary>
    public string? BinariesDirectory { get; init; }

    /// <summary>Pasta dos XMLs personalizados. Vazio = shared\xml, se existir; senão a pasta dos binários.</summary>
    public string? XmlDirectory { get; init; }

    public string StoreRootDirectory { get; init; } = "STORE";

    public string LogsDirectory { get; init; } = "Logs";

    /// <summary>Presets e estado. Vazio = shared\config, se existir; senão Config.</summary>
    public string? ConfigDirectory { get; init; }

    public string? ActivePreset { get; init; }
}
