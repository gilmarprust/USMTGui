namespace UsmtGui.Domain.Options;

/// <summary>Conjunto nomeado de opções de ScanState/LoadState.</summary>
public sealed record MigrationPreset
{
    public required string Name { get; init; }

    public string? Description { get; init; }

    public ScanStateOptions ScanState { get; init; } = new();

    public LoadStateOptions LoadState { get; init; } = new();
}
