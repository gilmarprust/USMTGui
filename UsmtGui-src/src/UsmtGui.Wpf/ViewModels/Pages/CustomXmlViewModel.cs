using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using UsmtGui.Application.Abstractions;
using UsmtGui.Application.Services;
using UsmtGui.Application.Workspace;
using UsmtGui.Application.Xml;
using UsmtGui.Wpf.Services;

namespace UsmtGui.Wpf.ViewModels.Pages;

public sealed record XmlFileRow(XmlFileInfo File, StatusKind Status, string Summary, IReadOnlyList<StatusLine> Details, bool InActivePreset)
{
    public string KindText => XmlFileClassifier.Label(File.Kind);
}

/// <summary>XMLs da pasta de binários com a verificação estrutural de cada um.</summary>
public sealed partial class CustomXmlViewModel(
    IWorkspaceCatalog catalog,
    XmlValidationService validation,
    IFileSystem fileSystem,
    IUsmtEnvironment environment,
    PresetState presets,
    IShellService shell) : PageViewModel
{
    public override string Title => "XMLs personalizados";

    public override string IconKey => "Icon.Code";

    public override string Subtitle => "Verificação dos XMLs de regras (/i) e de configuração (/config). Nenhum arquivo é alterado aqui.";

    public ObservableCollection<XmlFileRow> Files { get; } = [];

    [ObservableProperty]
    private XmlFileRow? _selected;

    [ObservableProperty]
    private string _content = string.Empty;

    [ObservableProperty]
    private bool _showStandard;

    public string XmlDirectory => environment.Paths.XmlDirectory;

    public override Task OnNavigatedToAsync() => RefreshAsync();

    partial void OnShowStandardChanged(bool value) => _ = RefreshAsync();

    [RelayCommand]
    private Task RefreshAsync() => RunBusyAsync(async () =>
    {
        await presets.EnsureLoadedAsync();
        var inPreset = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (presets.Active is { } preset)
        {
            foreach (var f in preset.ScanState.Common.MigrationXmlFiles.Concat(preset.LoadState.Common.MigrationXmlFiles)) inPreset.Add(f);
            if (preset.ScanState.Common.ConfigFile is { } config) inPreset.Add(config);
            inPreset.Add(preset.ScanState.UncondExcludeTemplate);
        }

        var files = (await catalog.GetXmlFilesAsync()).Where(f => ShowStandard || f.Kind != XmlFileKind.Standard).ToList();
        var previous = Selected?.File.Name;
        Files.Clear();
        foreach (var file in files)
        {
            var results = await validation.InspectAsync([file.Name], CancellationToken.None);
            var status = results.Any(r => r.Severity == XmlCheckSeverity.Error) ? StatusKind.Error
                : results.Any(r => r.Severity == XmlCheckSeverity.Warning) ? StatusKind.Warning
                : StatusKind.Ok;
            var errors = results.Count(r => r.Severity == XmlCheckSeverity.Error);
            var warnings = results.Count(r => r.Severity == XmlCheckSeverity.Warning);
            var summary = status switch
            {
                StatusKind.Error => $"{errors} erro(s), {warnings} aviso(s)",
                StatusKind.Warning => $"{warnings} aviso(s)",
                _ => results.FirstOrDefault()?.Message ?? "OK",
            };
            var details = results.Select(r => new StatusLine(r.Severity switch
            {
                XmlCheckSeverity.Error => StatusKind.Error,
                XmlCheckSeverity.Warning => StatusKind.Warning,
                _ => StatusKind.Info,
            }, r.Message)).ToList();
            Files.Add(new XmlFileRow(file, status, summary, details, inPreset.Contains(file.Name)));
        }

        Selected = Files.FirstOrDefault(f => f.File.Name == previous) ?? Files.FirstOrDefault();
    }, "Verificando XMLs...");

    partial void OnSelectedChanged(XmlFileRow? value)
    {
        if (value is not null) _ = LoadContentAsync(value.File.FullPath);
        else Content = string.Empty;
    }

    private async Task LoadContentAsync(string path)
    {
        try
        {
            var text = await fileSystem.ReadAllTextAsync(path);
            // MigApp.xml tem ~650 KB; limitar evita travar o TextBox.
            Content = text.Length > 200_000 ? text[..200_000] + "\n\n... (arquivo truncado na visualização)" : text;
        }
        catch (Exception ex)
        {
            Content = $"Não foi possível ler o arquivo: {ex.Message}";
        }
    }

    [RelayCommand]
    private void OpenFile()
    {
        if (Selected is not null) shell.OpenWith("notepad.exe", Selected.File.FullPath);
    }

    [RelayCommand]
    private void OpenFolder() => shell.OpenFolder(environment.Paths.XmlDirectory);
}
