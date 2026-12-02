using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using UsmtGui.Application.Abstractions;
using UsmtGui.Application.Services;
using UsmtGui.Application.Validation;
using UsmtGui.Application.Workspace;
using UsmtGui.Domain.Options;
using UsmtGui.Wpf.Services;
using UsmtGui.Wpf.ViewModels.Options;

namespace UsmtGui.Wpf.ViewModels.Pages;

/// <summary>Todas as opções do ScanState e do LoadState de um preset, com prévia do comando.</summary>
public sealed partial class OptionsViewModel : PageViewModel
{
    /// <summary>Usuário de exemplo na prévia: os usuários reais são escolhidos na tela do ScanState.</summary>
    public const string SampleSid = "<SID>";

    public static readonly IReadOnlyDictionary<string, string> SampleAccounts =
        new Dictionary<string, string> { [SampleSid] = @"DOMINIO\Usuario" };

    private readonly PresetState _presets;
    private readonly IWorkspaceCatalog _catalog;
    private readonly IUsmtEnvironment _environment;
    private readonly ScanStateService _scanState;
    private readonly LoadStateService _loadState;
    private readonly IDialogService _dialogs;
    private IReadOnlyList<XmlFileInfo> _available = [];
    private MigrationPreset? _original;
    private string? _requestedPreset;
    private bool _loadingPreset;

    public OptionsViewModel(
        PresetState presets,
        IWorkspaceCatalog catalog,
        IUsmtEnvironment environment,
        ScanStateService scanState,
        LoadStateService loadState,
        IDialogService dialogs)
    {
        _presets = presets;
        _catalog = catalog;
        _environment = environment;
        _scanState = scanState;
        _loadState = loadState;
        _dialogs = dialogs;
        Scan.Changed += (_, _) => OnEdited();
        Load.Changed += (_, _) => OnEdited();
    }

    public override string Title => "Opções";

    public override string IconKey => "Icon.Equalizer";

    public override string Subtitle => "Todas as opções do ScanState e do LoadState do preset. A prévia mostra o comando gerado.";

    public PresetState Presets => _presets;

    public ScanOptionsEditor Scan { get; } = new();

    public LoadOptionsEditor Load { get; } = new();

    public IReadOnlyList<Choice<VerbosityLevel>> VerbosityChoices => OptionChoices.Verbosity;

    public IReadOnlyList<Choice<EfsMode>> EfsChoices => OptionChoices.Efs;

    public IReadOnlyList<Choice<StoreType>> StoreTypeChoices => OptionChoices.StoreTypes;

    public IReadOnlyList<Choice<UserSelectionMode>> UserModeChoices => OptionChoices.UserModes;

    public IReadOnlyList<Choice<string>> StrengthChoices => OptionChoices.EncryptionStrengths;

    public ObservableCollection<StatusLine> Issues { get; } = [];

    [ObservableProperty]
    private string? _editingPresetName;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsLoadTab))]
    private bool _isScanTab = true;

    public bool IsLoadTab
    {
        get => !IsScanTab;
        set => IsScanTab = !value;
    }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand), nameof(DiscardCommand))]
    private bool _isDirty;

    [ObservableProperty]
    private string _scanPreview = string.Empty;

    [ObservableProperty]
    private string _loadPreview = string.Empty;

    /// <summary>Usado pela tela de Presets para abrir um preset específico.</summary>
    public void EditPreset(string name) => _requestedPreset = name;

    public override async Task OnNavigatedToAsync()
    {
        await _presets.EnsureLoadedAsync();
        _available = await _catalog.GetXmlFilesAsync();

        var target = _requestedPreset ?? EditingPresetName ?? _presets.ActiveName;
        _requestedPreset = null;
        if (_presets.Find(target) is null) target = _presets.ActiveName; // preset renomeado ou excluído

        // Trocar o preset passa pela confirmação de descarte; o mesmo preset só é relido se não houver edição pendente.
        if (target != EditingPresetName) EditingPresetName = target;
        else if (!IsDirty) LoadPreset(target);
    }

    partial void OnEditingPresetNameChanged(string? oldValue, string? newValue)
    {
        if (_loadingPreset) return;

        // Ao salvar, o preset é substituído na lista e o ComboBox envia null: mantém o atual.
        if (newValue is null && oldValue is not null)
        {
            _loadingPreset = true;
            EditingPresetName = oldValue;
            _loadingPreset = false;
            return;
        }

        if (IsDirty && oldValue is not null
            && !_dialogs.Confirm("Opções", $"Descartar as alterações não salvas em \"{oldValue}\"?"))
        {
            _loadingPreset = true;
            EditingPresetName = oldValue;
            _loadingPreset = false;
            return;
        }

        LoadPreset(newValue);
    }

    private void LoadPreset(string? name)
    {
        _original = _presets.Find(name);
        if (_original is null) return;

        Scan.Load(_original.ScanState, _available);
        Load.Load(_original.LoadState, _available);
        IsDirty = false;
        UpdatePreview();
    }

    [RelayCommand(CanExecute = nameof(IsDirty))]
    private async Task SaveAsync()
    {
        if (_original is null) return;

        var updated = Build(_original);
        await _presets.UpsertAsync(updated, _original.Name);
        _original = updated;
        IsDirty = false;
        StatusMessage = $"Preset \"{updated.Name}\" salvo.";
    }

    [RelayCommand(CanExecute = nameof(IsDirty))]
    private void Discard() => LoadPreset(EditingPresetName);

    [RelayCommand]
    private void MoveXmlUp(SelectableItem? item) => MoveXml(item, -1);

    [RelayCommand]
    private void MoveXmlDown(SelectableItem? item) => MoveXml(item, 1);

    private void MoveXml(SelectableItem? item, int delta)
    {
        if (item is null) return;
        var editor = IsScanTab ? Scan.Common : Load.Common;
        editor.MoveXml(item, delta);
    }

    private MigrationPreset Build(MigrationPreset original) => original with
    {
        ScanState = Scan.ToOptions(original.ScanState),
        LoadState = Load.ToOptions(original.LoadState),
    };

    private void OnEdited()
    {
        if (_original is null) return;
        IsDirty = true;
        UpdatePreview();
    }

    private void UpdatePreview()
    {
        if (_original is null) return;

        var preset = Build(_original);
        Issues.Clear();

        var scan = WithSampleUser(preset.ScanState);
        foreach (var issue in OptionsValidator.Validate(scan)) Issues.Add(new(StatusKind.Error, $"ScanState: {issue.Message}"));
        try
        {
            ScanPreview = _scanState.Preview(new ScanStateRequest(scan, _environment.ComputerName, [], SampleAccounts)).DisplayString;
        }
        catch (Exception ex)
        {
            ScanPreview = ex.Message;
        }

        var load = preset.LoadState with
        {
            Common = preset.LoadState.Common with { Users = preset.LoadState.Common.Users with { IncludedSids = [SampleSid] } },
        };
        foreach (var issue in OptionsValidator.Validate(load)) Issues.Add(new(StatusKind.Error, $"LoadState: {issue.Message}"));
        foreach (var tip in OptionsValidator.Recommend(preset)) Issues.Add(new(StatusKind.Warning, tip.Message));
        try
        {
            LoadPreview = _loadState.Preview(new LoadStateRequest(load, _environment.ComputerName, SampleAccounts)).DisplayString;
        }
        catch (Exception ex)
        {
            LoadPreview = ex.Message;
        }
    }

    private static ScanStateOptions WithSampleUser(ScanStateOptions options) => options with
    {
        Common = options.Common with { Users = options.Common.Users with { IncludedSids = [SampleSid] } },
    };
}
