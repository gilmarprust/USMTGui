using UsmtGui.Domain.Options;

namespace UsmtGui.Application.Abstractions;

public interface IPresetRepository
{
    Task<IReadOnlyList<MigrationPreset>> GetAllAsync(CancellationToken cancellationToken = default);

    /// <summary>Presets de fábrica .</summary>
    IReadOnlyList<MigrationPreset> GetDefaults();

    Task SaveAllAsync(IReadOnlyList<MigrationPreset> presets, CancellationToken cancellationToken = default);
}
