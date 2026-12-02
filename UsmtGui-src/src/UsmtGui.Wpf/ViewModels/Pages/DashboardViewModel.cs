using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using UsmtGui.Application.Abstractions;
using UsmtGui.Application.Services;
using UsmtGui.Application.Workspace;
using UsmtGui.Application.Xml;
using UsmtGui.Domain.Migration;
using UsmtGui.Domain.Users;
using UsmtGui.Wpf.Converters;
using UsmtGui.Wpf.Services;

namespace UsmtGui.Wpf.ViewModels.Pages;

public sealed record RunCardInfo(string Title, StatusKind Status, string Result, string When, string Detail);

/// <summary>Visão geral em cards: ambiente, perfis, stores, XMLs e última execução.</summary>
public sealed partial class DashboardViewModel(
    IUsmtEnvironment environment,
    IUserProfileProvider profileProvider,
    IWorkspaceCatalog catalog,
    IAppStateStore stateStore,
    XmlValidationService xmlValidation,
    PresetState presets,
    INavigator navigator,
    TimeProvider time) : PageViewModel
{
    public override string Title => "Dashboard";

    public override string IconKey => "Icon.Home";

    public IUsmtEnvironment Environment => environment;

    public PresetState Presets => presets;

    [ObservableProperty]
    private DateTimeOffset? _lastRefresh;

    // Ambiente
    public StatusKind BinariesStatus => environment.BinariesFound ? StatusKind.Ok : StatusKind.Error;

    public string BinariesText => environment.BinariesFound
        ? $"USMT {environment.UsmtVersion ?? "?"} ({environment.Architecture})"
        : "scanstate.exe/loadstate.exe não encontrados";

    public StatusKind AdminStatus => environment.IsElevated ? StatusKind.Ok : StatusKind.Error;

    public string AdminText => environment.IsElevated ? "Executando como administrador" : "Abra como administrador";

    public ObservableCollection<StatusLine> EnvironmentLines { get; } = [];

    // Perfis
    public ObservableCollection<UserProfile> Profiles { get; } = [];

    [ObservableProperty]
    private int _domainProfiles;

    [ObservableProperty]
    private int _localProfiles;

    [ObservableProperty]
    private int _unresolvedProfiles;

    // Stores
    public ObservableCollection<StoreInfo> Stores { get; } = [];

    [ObservableProperty]
    private string _storesTotal = "0 B";

    [ObservableProperty]
    private DriveSpaceInfo? _drive;

    [ObservableProperty]
    private string _driveText = "Unidade não disponível";

    [ObservableProperty]
    private bool _currentComputerHasStore;

    // XMLs
    [ObservableProperty]
    private int _xmlOk;

    [ObservableProperty]
    private int _xmlWarnings;

    [ObservableProperty]
    private int _xmlErrors;

    [ObservableProperty]
    private StatusKind _xmlStatus;

    // Execuções
    public ObservableCollection<RunCardInfo> Runs { get; } = [];

    public override async Task OnNavigatedToAsync() => await RefreshAsync();

    [RelayCommand]
    private Task RefreshAsync() => RunBusyAsync(async () =>
    {
        EnvironmentLines.Clear();
        EnvironmentLines.Add(new(environment.BinariesFound ? StatusKind.Ok : StatusKind.Error, "Binários do USMT", BinariesText));
        EnvironmentLines.Add(new(environment.IsElevated ? StatusKind.Ok : StatusKind.Error, "Administrador", AdminText));
        EnvironmentLines.Add(new(StatusKind.Info, "Arquitetura", environment.Architecture));
        EnvironmentLines.Add(new(StatusKind.Info, "Pasta da aplicação", environment.Paths.BaseDirectory));

        // As consultas rodam em paralelo; cada uma já sai da thread da UI.
        var profilesTask = profileProvider.GetProfilesAsync();
        var storesTask = catalog.GetStoresAsync();
        var xmlTask = catalog.GetXmlFilesAsync();
        var stateTask = stateStore.LoadAsync();

        var profiles = await SafeAsync(profilesTask, []);
        Profiles.Clear();
        foreach (var p in profiles.OrderByDescending(p => p.LastUse)) Profiles.Add(p);
        LocalProfiles = profiles.Count(p => p.IsLocalAccount);
        UnresolvedProfiles = profiles.Count(p => !p.IsResolved);
        DomainProfiles = profiles.Count - LocalProfiles - UnresolvedProfiles;

        var stores = await SafeAsync(storesTask, []);
        Stores.Clear();
        foreach (var s in stores) Stores.Add(s);
        StoresTotal = BytesConverter.Format(stores.Sum(s => s.SizeBytes));
        CurrentComputerHasStore = stores.Any(s => string.Equals(s.Name, environment.ComputerName, StringComparison.OrdinalIgnoreCase));

        Drive = catalog.GetWorkspaceDrive();
        DriveText = Drive is null
            ? "Unidade não disponível"
            : $"{BytesConverter.Format(Drive.FreeBytes)} livres de {BytesConverter.Format(Drive.TotalBytes)}";

        var xmlFiles = await SafeAsync(xmlTask, []);
        var custom = xmlFiles.Where(f => f.Kind == XmlFileKind.Custom).Select(f => f.Name).ToList();
        var results = custom.Count == 0 ? [] : await xmlValidation.InspectAsync(custom, CancellationToken.None);
        var byFile = results.GroupBy(r => r.File).ToList();
        XmlErrors = byFile.Count(g => g.Any(r => r.Severity == XmlCheckSeverity.Error));
        XmlWarnings = byFile.Count(g => g.All(r => r.Severity != XmlCheckSeverity.Error) && g.Any(r => r.Severity == XmlCheckSeverity.Warning));
        XmlOk = byFile.Count - XmlErrors - XmlWarnings;
        XmlStatus = XmlErrors > 0 ? StatusKind.Error : XmlWarnings > 0 ? StatusKind.Warning : custom.Count > 0 ? StatusKind.Ok : StatusKind.Unknown;

        var state = await SafeAsync(stateTask, new AppState());
        Runs.Clear();
        Runs.Add(ToRunCard("ScanState", state.LastScanState));
        Runs.Add(ToRunCard("LoadState", state.LastLoadState));

        LastRefresh = time.GetLocalNow();
    }, "Atualizando...");

    [RelayCommand]
    private void GoTo(string? page)
    {
        switch (page)
        {
            case "ScanState": navigator.NavigateTo<ScanStateViewModel>(); break;
            case "LoadState": navigator.NavigateTo<LoadStateViewModel>(); break;
            case "Xml": navigator.NavigateTo<CustomXmlViewModel>(); break;
            case "Logs": navigator.NavigateTo<LogsViewModel>(); break;
            case "Presets": navigator.NavigateTo<PresetsViewModel>(); break;
            case "Options": navigator.NavigateTo<OptionsViewModel>(); break;
        }
    }

    private static RunCardInfo ToRunCard(string title, RunSummary? run)
    {
        if (run is null) return new(title, StatusKind.Unknown, "Nenhuma execução registrada", "-", string.Empty);

        var status = run.ExitCode switch
        {
            UsmtExitCode.Success => StatusKind.Ok,
            UsmtExitCode.CompletedWithNonFatalErrors => StatusKind.Warning,
            _ => StatusKind.Error,
        };
        return new(title, status, UsmtExitCode.Describe(run.ExitCode), run.StartedAt.ToLocalTime().ToString("dd/MM/yyyy HH:mm"),
            $"{run.ComputerName} · store {run.StoreName} · {run.Duration:hh\\:mm\\:ss}");
    }

    private static async Task<T> SafeAsync<T>(Task<T> task, T fallback)
    {
        try
        {
            return await task;
        }
        catch (Exception)
        {
            // Um card com falha (ex.: registro inacessível) não pode derrubar os outros.
            return fallback;
        }
    }
}
