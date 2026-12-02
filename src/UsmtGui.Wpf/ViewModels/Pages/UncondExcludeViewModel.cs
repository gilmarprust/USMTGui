using System.IO;
using System.Collections.ObjectModel;
using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using UsmtGui.Application.Abstractions;
using UsmtGui.Application.Services;
using UsmtGui.Application.Xml;
using UsmtGui.Domain.Migration;
using UsmtGui.Wpf.Services;

namespace UsmtGui.Wpf.ViewModels.Pages;

public sealed partial class RootItemViewModel(RootItem item, bool selected) : ObservableObject
{
    public RootItem Item { get; } = item;

    public string Name => Item.Name;

    public string IconKey => Item.IsDirectory ? "Icon.Folder" : "Icon.Page";

    public bool CanSelect => !Item.IsWindowsManaged;

    public string Tag => Item.IsWindowsManaged ? "Windows" : Item.IsHiddenOrSystem ? "Oculto" : string.Empty;

    [ObservableProperty]
    private bool _isSelected = selected && !item.IsWindowsManaged;
}

/// <summary>
/// Itens da raiz do C: que vão para o UncondExclude.xml gerado em runtime.
/// O modelo (MigUncondExclude.xml) define o que já vem marcado; o arquivo original nunca é alterado.
/// </summary>
public sealed partial class UncondExcludeViewModel(
    IRootItemProvider rootItems,
    ScanStateService scanState,
    IUsmtEnvironment environment,
    PresetState presets,
    IShellService shell) : PageViewModel
{
    private UncondExcludeTemplate? _template;

    public override string Title => "UncondExclude";

    public override string IconKey => "Icon.Folder";

    public override string Subtitle => "Itens da raiz do C: que nunca entram no store. A escolha final é feita antes de cada ScanState.";

    public ObservableCollection<RootItemViewModel> Items { get; } = [];

    public ObservableCollection<string> TemplatePatterns { get; } = [];

    [ObservableProperty]
    private string _templateName = string.Empty;

    [ObservableProperty]
    private bool _templateFound;

    [ObservableProperty]
    private string _xmlPreview = string.Empty;

    [ObservableProperty]
    private int _selectedCount;

    [ObservableProperty]
    private bool _rootExclusionsEnabled;

    public override Task OnNavigatedToAsync() => RunBusyAsync(async () =>
    {
        await presets.EnsureLoadedAsync();
        var options = presets.Active?.ScanState ?? new Domain.Options.ScanStateOptions();
        TemplateName = options.UncondExcludeTemplate;
        RootExclusionsEnabled = options.UseRootExclusions;
        TemplateFound = File.Exists(environment.Paths.ResolveXml(TemplateName));

        _template = await scanState.LoadExcludeTemplateAsync(options, CancellationToken.None);
        TemplatePatterns.Clear();
        foreach (var pattern in _template.RootPatterns) TemplatePatterns.Add(pattern);

        var items = await rootItems.GetRootItemsAsync();
        foreach (var item in Items) item.PropertyChanged -= OnItemChanged;
        Items.Clear();
        foreach (var item in items.OrderBy(i => i.IsWindowsManaged).ThenByDescending(i => i.IsDirectory).ThenBy(i => i.Name, StringComparer.OrdinalIgnoreCase))
        {
            var vm = new RootItemViewModel(item, _template.IsExcludedByDefault(item));
            vm.PropertyChanged += OnItemChanged;
            Items.Add(vm);
        }

        UpdatePreview();
    }, "Lendo a raiz do C:...");

    [RelayCommand]
    private void ResetToTemplate()
    {
        if (_template is null) return;
        foreach (var item in Items) item.IsSelected = item.CanSelect && _template.IsExcludedByDefault(item.Item);
    }

    [RelayCommand]
    private void ClearSelection()
    {
        foreach (var item in Items) item.IsSelected = false;
    }

    [RelayCommand]
    private void OpenTemplate() => shell.OpenFile(environment.Paths.ResolveXml(TemplateName));

    private void OnItemChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(RootItemViewModel.IsSelected)) UpdatePreview();
    }

    private void UpdatePreview()
    {
        var selected = Items.Where(i => i.IsSelected).Select(i => i.Item).ToList();
        SelectedCount = selected.Count;
        try
        {
            XmlPreview = _template?.Render(selected) ?? string.Empty;
        }
        catch (Exception ex)
        {
            XmlPreview = $"Não foi possível gerar o XML: {ex.Message}";
        }
    }
}
