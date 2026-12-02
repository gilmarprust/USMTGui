using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using UsmtGui.Application.Workspace;
using UsmtGui.Domain.Options;

namespace UsmtGui.Wpf.ViewModels.Options;

/// <summary>Opções exclusivas do ScanState.</summary>
public sealed partial class ScanOptionsEditor : ObservableObject
{
    private bool _loading;

    public ScanOptionsEditor() => Common.Changed += (_, _) => RaiseChanged();

    public event EventHandler? Changed;

    public CommonOptionsEditor Common { get; } = new();

    public ObservableCollection<string> TemplateChoices { get; } = [];

    [ObservableProperty] private bool _overwrite;
    [ObservableProperty] private bool _localOnly;
    [ObservableProperty] private bool _useVolumeShadowCopy;
    [ObservableProperty] private EfsMode _efs;
    [ObservableProperty] private bool _scanApps;
    [ObservableProperty] private bool _listFiles;
    [ObservableProperty] private bool _estimateSize;
    [ObservableProperty] private bool _disableTelemetry;
    [ObservableProperty] private bool _useRootExclusions;
    [ObservableProperty] private string _uncondExcludeTemplate = string.Empty;

    public void Load(ScanStateOptions options, IReadOnlyList<XmlFileInfo> available)
    {
        _loading = true;
        try
        {
            Common.Load(options.Common, available);
            Overwrite = options.Overwrite;
            LocalOnly = options.LocalOnly;
            UseVolumeShadowCopy = options.UseVolumeShadowCopy;
            Efs = options.Efs;
            ScanApps = options.ScanApps;
            ListFiles = options.ListFiles;
            EstimateSize = options.EstimateSize;
            DisableTelemetry = options.DisableTelemetry;
            UseRootExclusions = options.UseRootExclusions;

            TemplateChoices.Clear();
            foreach (var info in available.Where(a => a.Kind == XmlFileKind.Custom)) TemplateChoices.Add(info.Name);
            if (!TemplateChoices.Contains(options.UncondExcludeTemplate)) TemplateChoices.Insert(0, options.UncondExcludeTemplate);
            UncondExcludeTemplate = options.UncondExcludeTemplate;
        }
        finally
        {
            _loading = false;
        }
    }

    public ScanStateOptions ToOptions(ScanStateOptions original) => original with
    {
        Common = Common.ToOptions(original.Common),
        Overwrite = Overwrite,
        LocalOnly = LocalOnly,
        UseVolumeShadowCopy = UseVolumeShadowCopy,
        Efs = Efs,
        ScanApps = ScanApps,
        ListFiles = ListFiles,
        EstimateSize = EstimateSize,
        DisableTelemetry = DisableTelemetry,
        UseRootExclusions = UseRootExclusions,
        UncondExcludeTemplate = UncondExcludeTemplate,
    };

    protected override void OnPropertyChanged(PropertyChangedEventArgs e)
    {
        base.OnPropertyChanged(e);
        RaiseChanged();
    }

    private void RaiseChanged()
    {
        if (!_loading) Changed?.Invoke(this, EventArgs.Empty);
    }
}

/// <summary>Opções exclusivas do LoadState.</summary>
public sealed partial class LoadOptionsEditor : ObservableObject
{
    private bool _loading;

    public LoadOptionsEditor()
    {
        Common.Changed += (_, _) => RaiseChanged();
        MoveUsers.CollectionChanged += OnMappingsChanged;
        MoveDomains.CollectionChanged += OnMappingsChanged;
    }

    public event EventHandler? Changed;

    public CommonOptionsEditor Common { get; } = new();

    public ObservableCollection<MappingRow> MoveUsers { get; } = [];

    public ObservableCollection<MappingRow> MoveDomains { get; } = [];

    [ObservableProperty] private bool _createLocalAccounts;
    [ObservableProperty] private string _localAccountPassword = string.Empty;
    [ObservableProperty] private bool _enableLocalAccounts;

    public void Load(LoadStateOptions options, IReadOnlyList<XmlFileInfo> available)
    {
        _loading = true;
        try
        {
            Common.Load(options.Common, available);
            CreateLocalAccounts = options.CreateLocalAccounts;
            LocalAccountPassword = options.LocalAccountPassword ?? string.Empty;
            EnableLocalAccounts = options.EnableLocalAccounts;
            Fill(MoveUsers, options.MoveUsers);
            Fill(MoveDomains, options.MoveDomains);
        }
        finally
        {
            _loading = false;
        }
    }

    public LoadStateOptions ToOptions(LoadStateOptions original) => original with
    {
        Common = Common.ToOptions(original.Common),
        CreateLocalAccounts = CreateLocalAccounts,
        LocalAccountPassword = CreateLocalAccounts && LocalAccountPassword.Length > 0 ? LocalAccountPassword : null,
        EnableLocalAccounts = CreateLocalAccounts && EnableLocalAccounts,
        MoveUsers = MoveUsers.Select(m => new AccountMapping(m.Source.Trim(), m.Target.Trim())).ToList(),
        MoveDomains = MoveDomains.Select(m => new AccountMapping(m.Source.Trim(), m.Target.Trim())).ToList(),
    };

    [RelayCommand]
    private void AddUserMapping() => MoveUsers.Add(new MappingRow());

    [RelayCommand]
    private void AddDomainMapping() => MoveDomains.Add(new MappingRow());

    [RelayCommand]
    private void RemoveMapping(MappingRow? row)
    {
        if (row is null) return;
        if (!MoveUsers.Remove(row)) MoveDomains.Remove(row);
    }

    protected override void OnPropertyChanged(PropertyChangedEventArgs e)
    {
        base.OnPropertyChanged(e);
        RaiseChanged();
    }

    private void Fill(ObservableCollection<MappingRow> target, IEnumerable<AccountMapping> source)
    {
        target.Clear();
        foreach (var map in source) target.Add(new MappingRow { Source = map.Source, Target = map.Target });
    }

    private void OnMappingsChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        foreach (MappingRow row in e.NewItems ?? Array.Empty<MappingRow>()) row.PropertyChanged += (_, _) => RaiseChanged();
        RaiseChanged();
    }

    private void RaiseChanged()
    {
        if (!_loading) Changed?.Invoke(this, EventArgs.Empty);
    }
}
