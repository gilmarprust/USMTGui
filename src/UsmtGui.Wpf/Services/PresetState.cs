using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using UsmtGui.Application.Abstractions;
using UsmtGui.Domain.Options;

namespace UsmtGui.Wpf.Services;

/// <summary>
/// Presets compartilhados entre a barra superior e as telas de Configuração.
/// Toda alteração é gravada em Config\presets.json e o preset ativo em Config\state.json.
/// </summary>
public sealed partial class PresetState(IPresetRepository repository, IAppStateStore stateStore) : ObservableObject
{
    private Task? _loadTask;

    public ObservableCollection<MigrationPreset> Presets { get; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Active))]
    private string? _activeName;

    public MigrationPreset? Active =>
        Presets.FirstOrDefault(p => p.Name == ActiveName) ?? Presets.FirstOrDefault();

    /// <summary>Disparado quando um preset é criado, alterado ou removido.</summary>
    public event EventHandler? PresetsChanged;

    /// <summary>Carrega uma única vez; chamadas simultâneas aguardam a mesma leitura.</summary>
    public Task EnsureLoadedAsync() => _loadTask ??= LoadAsync();

    private async Task LoadAsync()
    {
        var presets = await repository.GetAllAsync();
        var state = await stateStore.LoadAsync();
        Presets.Clear();
        foreach (var preset in presets) Presets.Add(preset);

        ActiveName = presets.Any(p => p.Name == state.ActivePreset) ? state.ActivePreset : presets.FirstOrDefault()?.Name;
    }

    public MigrationPreset? Find(string? name) => Presets.FirstOrDefault(p => p.Name == name);

    public async Task SetActiveAsync(string name)
    {
        if (Find(name) is null || name == ActiveName) return;
        ActiveName = name;
        var state = await stateStore.LoadAsync();
        await stateStore.SaveAsync(state with { ActivePreset = name });
    }

    /// <summary>Inclui ou substitui um preset. <paramref name="originalName"/> permite renomear.</summary>
    public async Task UpsertAsync(MigrationPreset preset, string? originalName = null)
    {
        var index = IndexOf(originalName ?? preset.Name);
        if (index >= 0) Presets[index] = preset;
        else Presets.Add(preset);

        var wasActive = originalName is not null && originalName == ActiveName;
        await SaveAsync();
        if (wasActive && originalName != preset.Name) await SetActiveAsync(preset.Name);
        else OnPropertyChanged(nameof(Active));
    }

    public async Task RemoveAsync(string name)
    {
        var index = IndexOf(name);
        if (index < 0 || Presets.Count == 1) return;

        Presets.RemoveAt(index);
        await SaveAsync();
        if (name == ActiveName) await SetActiveAsync(Presets[0].Name);
    }

    public async Task ResetToDefaultsAsync(IReadOnlyList<MigrationPreset> defaults)
    {
        Presets.Clear();
        foreach (var preset in defaults) Presets.Add(preset);
        await SaveAsync();
        ActiveName = null;
        await SetActiveAsync(defaults[0].Name);
    }

    public string UniqueName(string baseName)
    {
        var name = baseName;
        for (var i = 2; Find(name) is not null; i++) name = $"{baseName} ({i})";
        return name;
    }

    private int IndexOf(string name)
    {
        for (var i = 0; i < Presets.Count; i++)
        {
            if (Presets[i].Name == name) return i;
        }

        return -1;
    }

    private async Task SaveAsync()
    {
        await repository.SaveAllAsync(Presets.ToList());
        PresetsChanged?.Invoke(this, EventArgs.Empty);
    }
}
