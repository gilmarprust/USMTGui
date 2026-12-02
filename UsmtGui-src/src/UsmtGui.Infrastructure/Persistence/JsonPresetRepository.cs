using System.Text.Json;
using UsmtGui.Application.Abstractions;
using UsmtGui.Domain.Options;

namespace UsmtGui.Infrastructure.Persistence;

/// <summary>Presets em Config\presets.json. Se o arquivo não existir, usa os presets padrão.</summary>
public sealed class JsonPresetRepository(IUsmtEnvironment environment) : IPresetRepository
{
    private string FilePath => Path.Combine(environment.Paths.ConfigDirectory, "presets.json");

    public async Task<IReadOnlyList<MigrationPreset>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        if (!File.Exists(FilePath)) return DefaultPresets.All;

        await using var stream = File.OpenRead(FilePath);
        var presets = await JsonSerializer
            .DeserializeAsync<List<MigrationPreset>>(stream, JsonOptions.Default, cancellationToken)
            .ConfigureAwait(false);
        return presets is { Count: > 0 } ? presets : DefaultPresets.All;
    }

    public IReadOnlyList<MigrationPreset> GetDefaults() => DefaultPresets.All;

    public async Task SaveAllAsync(IReadOnlyList<MigrationPreset> presets, CancellationToken cancellationToken = default)
    {
        Directory.CreateDirectory(environment.Paths.ConfigDirectory);
        var temp = FilePath + ".tmp";
        await using (var stream = File.Create(temp))
        {
            await JsonSerializer.SerializeAsync(stream, presets, JsonOptions.Default, cancellationToken).ConfigureAwait(false);
        }

        File.Move(temp, FilePath, overwrite: true);
    }
}
