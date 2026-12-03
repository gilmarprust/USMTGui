using System.Collections.ObjectModel;
using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using UsmtGui.Application.Abstractions;
using UsmtGui.Application.Workspace;
using UsmtGui.Wpf.Services;

namespace UsmtGui.Wpf.ViewModels.Pages;

/// <summary>Logs gravados em Logs\ (um subdiretório por computador).</summary>
public sealed partial class LogsViewModel(IWorkspaceCatalog catalog, IUsmtEnvironment environment, IShellService shell) : PageViewModel
{
    private const int MaxPreviewChars = 300_000;

    private IReadOnlyList<LogFileInfo> _all = [];

    public override string Title => "Logs";

    public override string IconKey => "Icon.Report";

    public override string Subtitle => "Logs do ScanState, LoadState e /genconfig gravados na pasta Logs do HD externo.";

    public ObservableCollection<LogFileInfo> Logs { get; } = [];

    [ObservableProperty]
    private LogFileInfo? _selected;

    [ObservableProperty]
    private string _content = string.Empty;

    [ObservableProperty]
    private string _filter = string.Empty;

    [ObservableProperty]
    private bool _errorsOnly;

    public string LogsDirectory => environment.Paths.LogsDirectory;

    /// <summary>CMTrace.exe encontrado (shared, Logs ou raiz); sem ele, o log abre no Notepad.</summary>
    public bool HasCmTrace => CmTracePath is not null;

    public string OpenLogText => HasCmTrace ? "Abrir no CMTrace" : "Abrir no Notepad";

    private string? CmTracePath => CmTraceLocator.Find(environment.Paths);

    public override Task OnNavigatedToAsync() => RefreshAsync();

    [RelayCommand]
    private Task RefreshAsync() => RunBusyAsync(async () =>
    {
        _all = await catalog.GetLogsAsync();
        ApplyFilter();
        OnPropertyChanged(nameof(HasCmTrace));
        OnPropertyChanged(nameof(OpenLogText));
    }, "Lendo logs...");

    partial void OnFilterChanged(string value) => ApplyFilter();

    partial void OnErrorsOnlyChanged(bool value)
    {
        if (Selected is not null) _ = LoadAsync(Selected);
    }

    partial void OnSelectedChanged(LogFileInfo? value)
    {
        if (value is not null) _ = LoadAsync(value);
        else Content = string.Empty;
    }

    private void ApplyFilter()
    {
        var previous = Selected?.FullPath;
        Logs.Clear();
        foreach (var log in _all.Where(l => Filter.Length == 0 || l.RelativePath.Contains(Filter, StringComparison.OrdinalIgnoreCase)))
        {
            Logs.Add(log);
        }

        Selected = Logs.FirstOrDefault(l => l.FullPath == previous) ?? Logs.FirstOrDefault();
    }

    private async Task LoadAsync(LogFileInfo log)
    {
        try
        {
            // FileShare.ReadWrite: o USMT pode estar escrevendo o log neste momento.
            var text = await Task.Run(() =>
            {
                using var stream = new FileStream(log.FullPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
                using var reader = new StreamReader(stream, detectEncodingFromByteOrderMarks: true);
                return reader.ReadToEnd();
            });

            if (ErrorsOnly)
            {
                text = string.Join(Environment.NewLine, text.Split('\n')
                    .Where(l => l.Contains("Error", StringComparison.OrdinalIgnoreCase) || l.Contains("Warning", StringComparison.OrdinalIgnoreCase))
                    .Select(l => l.TrimEnd('\r')));
                if (text.Length == 0) text = "Nenhuma linha com Error ou Warning.";
            }

            // Mostra o fim do arquivo, que é onde estão o resultado e o código de retorno.
            Content = text.Length > MaxPreviewChars ? "... (início omitido)\n" + text[^MaxPreviewChars..] : text;
        }
        catch (Exception ex)
        {
            Content = $"Não foi possível ler o log: {ex.Message}";
        }
    }

    [RelayCommand]
    private void OpenInCmTrace()
    {
        if (Selected is null) return;
        if (CmTracePath is { } cmTrace) shell.OpenWith(cmTrace, Selected.FullPath);
        else shell.OpenWith("notepad.exe", Selected.FullPath);
        OnPropertyChanged(nameof(HasCmTrace));
        OnPropertyChanged(nameof(OpenLogText));
    }

    [RelayCommand]
    private void OpenFolder() => shell.OpenFolder(environment.Paths.LogsDirectory);
}
