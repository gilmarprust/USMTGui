using System.Collections.Specialized;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using UsmtGui.Application.Abstractions;
using UsmtGui.Domain.Options;
using UsmtGui.Wpf.Services;

namespace UsmtGui.Wpf.ViewModels.Pages;

/// <summary>Lista de presets : criar, duplicar, renomear, excluir e ativar.</summary>
public sealed partial class PresetsViewModel : PageViewModel
{
    private readonly PresetState _presets;
    private readonly IPresetRepository _repository;
    private readonly IDialogService _dialogs;
    private readonly INavigator _navigator;
    private readonly OptionsViewModel _options;

    public PresetsViewModel(PresetState presets, IPresetRepository repository, IDialogService dialogs, INavigator navigator, OptionsViewModel options)
    {
        _presets = presets;
        _repository = repository;
        _dialogs = dialogs;
        _navigator = navigator;
        _options = options;
        presets.Presets.CollectionChanged += OnPresetsChanged;
        presets.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(PresetState.ActiveName)) RefreshCommands();
        };
    }

    public override string Title => "Presets";

    public override string IconKey => "Icon.List";

    public override string Subtitle => "Conjuntos de opções prontos. O preset ativo é usado pelo ScanState e pelo LoadState.";

    public PresetState Presets => _presets;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand), nameof(DeleteCommand), nameof(ActivateCommand), nameof(DuplicateCommand), nameof(EditOptionsCommand))]
    [NotifyPropertyChangedFor(nameof(IsSelectedActive), nameof(HasSelection))]
    private MigrationPreset? _selected;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand))]
    private string _editName = string.Empty;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand))]
    private string _editDescription = string.Empty;

    public bool HasSelection => Selected is not null;

    public bool IsSelectedActive => Selected is not null && Selected.Name == _presets.ActiveName;

    public override async Task OnNavigatedToAsync()
    {
        await _presets.EnsureLoadedAsync();
        Selected ??= _presets.Active;
    }

    partial void OnSelectedChanged(MigrationPreset? value)
    {
        EditName = value?.Name ?? string.Empty;
        EditDescription = value?.Description ?? string.Empty;
    }

    private bool CanSave() =>
        Selected is not null
        && !string.IsNullOrWhiteSpace(EditName)
        && (EditName.Trim() != Selected.Name || EditDescription != (Selected.Description ?? string.Empty));

    [RelayCommand(CanExecute = nameof(CanSave))]
    private async Task SaveAsync()
    {
        var name = EditName.Trim();
        if (name != Selected!.Name && _presets.Find(name) is not null)
        {
            _dialogs.ShowError("Presets", $"Já existe um preset chamado \"{name}\".");
            return;
        }

        var updated = Selected with { Name = name, Description = string.IsNullOrWhiteSpace(EditDescription) ? null : EditDescription.Trim() };
        await _presets.UpsertAsync(updated, Selected.Name);
        Selected = updated;
        StatusMessage = "Preset salvo.";
    }

    [RelayCommand]
    private async Task NewAsync()
    {
        var preset = _repository.GetDefaults()[0] with
        {
            Name = _presets.UniqueName("Novo preset"),
            Description = "Criado a partir do preset Padrão.",
        };
        await _presets.UpsertAsync(preset);
        Selected = preset;
    }

    [RelayCommand(CanExecute = nameof(HasSelection))]
    private async Task DuplicateAsync()
    {
        var copy = Selected! with { Name = _presets.UniqueName($"{Selected!.Name} - cópia") };
        await _presets.UpsertAsync(copy);
        Selected = copy;
    }

    private bool CanDelete() => Selected is not null && _presets.Presets.Count > 1;

    [RelayCommand(CanExecute = nameof(CanDelete))]
    private async Task DeleteAsync()
    {
        if (!_dialogs.Confirm("Excluir preset", $"Excluir o preset \"{Selected!.Name}\"?")) return;
        await _presets.RemoveAsync(Selected.Name);
        Selected = _presets.Active;
    }

    private bool CanActivate() => Selected is not null && !IsSelectedActive;

    [RelayCommand(CanExecute = nameof(CanActivate))]
    private async Task ActivateAsync()
    {
        await _presets.SetActiveAsync(Selected!.Name);
        OnPropertyChanged(nameof(IsSelectedActive));
        StatusMessage = $"\"{Selected.Name}\" agora é o preset ativo.";
    }

    [RelayCommand(CanExecute = nameof(HasSelection))]
    private void EditOptions()
    {
        _options.EditPreset(Selected!.Name);
        _navigator.NavigateTo<OptionsViewModel>();
    }

    [RelayCommand]
    private async Task ResetDefaultsAsync()
    {
        if (!_dialogs.Confirm("Restaurar presets", "Substituir todos os presets pelos presets padrão? As alterações feitas aqui serão perdidas.")) return;
        await _presets.ResetToDefaultsAsync(_repository.GetDefaults());
        Selected = _presets.Active;
        StatusMessage = "Presets padrão restaurados.";
    }

    private void OnPresetsChanged(object? sender, NotifyCollectionChangedEventArgs e) => RefreshCommands();

    private void RefreshCommands()
    {
        OnPropertyChanged(nameof(IsSelectedActive));
        DeleteCommand.NotifyCanExecuteChanged();
        ActivateCommand.NotifyCanExecuteChanged();
    }
}

