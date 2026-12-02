using System.Collections.ObjectModel;
using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using UsmtGui.Application.Abstractions;
using UsmtGui.Application.Services;
using UsmtGui.Application.Workspace;
using UsmtGui.Application.Xml;
using UsmtGui.Domain.Options;
using UsmtGui.Wpf.Services;

namespace UsmtGui.Wpf.ViewModels.Pages;

/// <summary>Nó da árvore de componentes do Config.xml.</summary>
public sealed partial class ConfigComponentViewModel : ObservableObject
{
    private readonly ConfigComponent _component;
    private readonly Action _changed;

    public ConfigComponentViewModel(ConfigComponent component, Action changed)
    {
        _component = component;
        _changed = changed;
        _migrate = component.Migrate;
        Children = new(component.Children.Select(c => new ConfigComponentViewModel(c, changed)));
    }

    public string Name => _component.DisplayName;

    public string Section => _component.Section;

    public ObservableCollection<ConfigComponentViewModel> Children { get; }

    [ObservableProperty]
    private bool _migrate;

    [ObservableProperty]
    private bool _isExpanded;

    partial void OnMigrateChanged(bool value)
    {
        _component.Migrate = value;
        _changed();
    }
}

public sealed record ConfigSection(string Name, string Title, ObservableCollection<ConfigComponentViewModel> Components);

/// <summary>Edição dos componentes de um Config.xml e geração de um novo com /genconfig.</summary>
public sealed partial class ConfigXmlViewModel(
    ConfigXmlService configXml,
    IWorkspaceCatalog catalog,
    IUsmtEnvironment environment,
    PresetState presets,
    IDialogService dialogs,
    IShellService shell) : PageViewModel
{
    private ConfigXmlDocument? _document;
    private CancellationTokenSource? _generateCts;

    public override string Title => "config.xml";

    public override string IconKey => "Icon.Page";

    public override string Subtitle => "Liga e desliga componentes do Config.xml (/config) ou gera um novo com scanstate /genconfig.";

    public ObservableCollection<string> Files { get; } = [];

    public ObservableCollection<ConfigSection> Sections { get; } = [];

    public ObservableCollection<string> GenerateLog { get; } = [];

    [ObservableProperty]
    private string? _selectedFile;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand))]
    private bool _isDirty;

    [ObservableProperty]
    private int _componentCount;

    [ObservableProperty]
    private string _newFileName = "Config_Novo.xml";

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(GenerateCommand), nameof(CancelGenerateCommand))]
    private bool _isGenerating;

    public bool CanRunUsmt => environment.BinariesFound;

    public override Task OnNavigatedToAsync() => RunBusyAsync(async () =>
    {
        await presets.EnsureLoadedAsync();
        var files = await catalog.GetXmlFilesAsync();
        var current = SelectedFile ?? presets.Active?.ScanState.Common.ConfigFile;
        Files.Clear();
        foreach (var f in files.Where(f => f.Kind == XmlFileKind.Config)) Files.Add(f.Name);

        if (!IsDirty)
        {
            SelectedFile = null;
            SelectedFile = Files.Contains(current ?? string.Empty) ? current : Files.FirstOrDefault();
        }
    });

    partial void OnSelectedFileChanged(string? value)
    {
        if (value is not null) _ = LoadFileAsync(value);
    }

    private Task LoadFileAsync(string file) => RunBusyAsync(async () =>
    {
        Sections.Clear();
        _document = await configXml.LoadAsync(file, CancellationToken.None);
        foreach (var section in ConfigXmlDocument.ComponentSections)
        {
            var components = _document.Components.Where(c => c.Section == section).Select(c => new ConfigComponentViewModel(c, () => IsDirty = true));
            Sections.Add(new ConfigSection(section, SectionTitle(section), new(components)));
        }

        ComponentCount = _document.Flatten().Count();
        IsDirty = false;
    }, "Lendo o arquivo...");

    [RelayCommand(CanExecute = nameof(IsDirty))]
    private async Task SaveAsync()
    {
        if (_document is null || SelectedFile is null) return;
        if (!dialogs.Confirm("Salvar config.xml", $"Gravar as alterações em {SelectedFile}? O arquivo atual será substituído.")) return;

        await RunBusyAsync(async () =>
        {
            await configXml.SaveAsync(SelectedFile, _document, CancellationToken.None);
            IsDirty = false;
            StatusMessage = $"{SelectedFile} salvo.";
        });
    }

    [RelayCommand]
    private void SetAll(string? value)
    {
        var migrate = value == "true";
        foreach (var node in Sections.SelectMany(s => s.Components).SelectMany(Flatten)) node.Migrate = migrate;
    }

    [RelayCommand]
    private void OpenFile()
    {
        if (SelectedFile is not null) shell.OpenFile(environment.Paths.ResolveXml(SelectedFile));
    }

    private bool CanGenerate() => !IsGenerating && CanRunUsmt;

    [RelayCommand(CanExecute = nameof(CanGenerate))]
    private async Task GenerateAsync()
    {
        var name = NewFileName.Trim();
        if (string.IsNullOrEmpty(name) || name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
        {
            dialogs.ShowError("Gerar config.xml", "Informe um nome de arquivo válido.");
            return;
        }

        if (!name.EndsWith(".xml", StringComparison.OrdinalIgnoreCase)) name += ".xml";
        var exists = File.Exists(environment.Paths.ResolveXml(name));
        if (exists && !dialogs.Confirm("Gerar config.xml", $"{name} já existe. Substituir pelo novo arquivo gerado?")) return;

        GenerateLog.Clear();
        IsGenerating = true;
        _generateCts = new CancellationTokenSource();
        var output = new Progress<ProcessOutputLine>(line => GenerateLog.Add(line.Text));
        try
        {
            var common = presets.Active?.ScanState.Common ?? new CommonOptions();
            await configXml.GenerateAsync(name, common, exists, output, _generateCts.Token);
            StatusMessage = $"{name} gerado.";
            if (!Files.Contains(name)) Files.Add(name);
            SelectedFile = null;
            SelectedFile = name;
        }
        catch (OperationCanceledException)
        {
            StatusMessage = "Geração cancelada.";
        }
        catch (Exception ex)
        {
            StatusMessage = $"Erro: {ex.Message}";
        }
        finally
        {
            IsGenerating = false;
            _generateCts.Dispose();
            _generateCts = null;
        }
    }

    [RelayCommand(CanExecute = nameof(IsGenerating))]
    private void CancelGenerate() => _generateCts?.Cancel();

    private static IEnumerable<ConfigComponentViewModel> Flatten(ConfigComponentViewModel node) =>
        node.Children.SelectMany(Flatten).Prepend(node);

    private static string SectionTitle(string section) => section switch
    {
        "Applications" => "Aplicativos",
        "Documents" => "Documentos",
        "WindowsComponents" => "Componentes do Windows",
        _ => section,
    };
}
