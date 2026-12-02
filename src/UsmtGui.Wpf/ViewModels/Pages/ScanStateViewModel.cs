using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Windows.Data;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using UsmtGui.Application.Abstractions;
using UsmtGui.Application.Progress;
using UsmtGui.Application.Services;
using UsmtGui.Application.Validation;
using UsmtGui.Application.Workspace;
using UsmtGui.Application.Xml;
using UsmtGui.Domain.Migration;
using UsmtGui.Domain.Options;
using UsmtGui.Domain.Users;
using UsmtGui.Wpf.Converters;
using UsmtGui.Wpf.Services;

namespace UsmtGui.Wpf.ViewModels.Pages;

/// <summary>Perfil da máquina na lista do ScanState.</summary>
public sealed partial class UserProfileRowViewModel(UserProfile profile, bool selected) : ObservableObject
{
    public UserProfile Profile { get; } = profile;

    public string Name => Profile.DisplayName;

    public string Sid => Profile.Sid;

    public string ProfilePath => Profile.ProfilePath;

    public string LastUseText => Profile.LastUse is { } last ? $"Último uso {last.LocalDateTime:dd/MM/yyyy HH:mm}" : "Último uso desconhecido";

    /// <summary>Selo: Local, Domínio ou "Não resolvido" (conta apagada do domínio ou fora da rede).</summary>
    public string Kind => !Profile.IsResolved ? "Não resolvido" : Profile.IsLocalAccount ? "Local" : "Domínio";

    [ObservableProperty]
    private bool _isSelected = selected;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SizeText))]
    private long? _sizeBytes;

    public string SizeText => SizeBytes is { } size ? BytesConverter.Format(size) : "calculando...";
}

/// <summary>
/// Tela do ScanState: escolha dos perfis, itens da raiz do C: para o UncondExclude.xml,
/// execução assíncrona com progresso (arquivo /progress), log em tempo real e cancelamento.
/// </summary>
public sealed partial class ScanStateViewModel : PageViewModel
{
    private readonly IUsmtEnvironment _environment;
    private readonly ScanStateService _scanState;
    private readonly IUserProfileProvider _profileProvider;
    private readonly IRootItemProvider _rootItemProvider;
    private readonly IDirectorySizeCalculator _sizeCalculator;
    private readonly IAppStateStore _stateStore;
    private readonly PresetState _presets;
    private readonly INavigator _navigator;
    private readonly IDialogService _dialogs;
    private readonly IShellService _shell;
    private readonly TimeProvider _time;
    private readonly MigrationMonitor _monitor;

    private UncondExcludeTemplate? _template;
    private CancellationTokenSource? _runCancellation;
    private CancellationTokenSource? _sizeCancellation;
    private bool _loaded;

    public ScanStateViewModel(
        IUsmtEnvironment environment,
        ScanStateService scanState,
        IUserProfileProvider profileProvider,
        IRootItemProvider rootItemProvider,
        IDirectorySizeCalculator sizeCalculator,
        IAppStateStore stateStore,
        PresetState presets,
        INavigator navigator,
        IDialogService dialogs,
        IShellService shell,
        TimeProvider time,
        MigrationMonitor monitor)
    {
        _environment = environment;
        _scanState = scanState;
        _profileProvider = profileProvider;
        _rootItemProvider = rootItemProvider;
        _sizeCalculator = sizeCalculator;
        _stateStore = stateStore;
        _presets = presets;
        _navigator = navigator;
        _dialogs = dialogs;
        _shell = shell;
        _time = time;
        _monitor = monitor;

        // Uma execução por vez: LoadState em andamento bloqueia o botão daqui.
        _monitor.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(MigrationMonitor.IsRunning)) StartCommand.NotifyCanExecuteChanged();
        };
    }

    public override string Title => "ScanState";

    public override string IconKey => "Icon.Upload";

    public override string Subtitle => "Captura dos perfis deste computador para o store no HD externo.";

    public PresetState Presets => _presets;

    public string StorePath => Path.Combine(_environment.Paths.StoreRootDirectory, _environment.ComputerName);

    public ObservableCollection<UserProfileRowViewModel> Users { get; } = [];

    public ObservableCollection<RootItemViewModel> RootItems { get; } = [];

    public ObservableCollection<StatusLine> Checks { get; } = [];

    // ---------- Usuários ----------

    [ObservableProperty]
    private int _selectedUserCount;

    [ObservableProperty]
    private long _selectedUsersSize;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SizeNote))]
    private bool _sizesPending;

    public string SizeNote => SizesPending ? "(calculando tamanhos...)" : string.Empty;

    /// <summary>Verdadeiro quando o preset escolhe os usuários (/ue:* /ui:SID). Senão, a lista é só informativa.</summary>
    [ObservableProperty]
    private bool _usesUserSelection = true;

    [ObservableProperty]
    private string _userModeText = string.Empty;

    // ---------- Exclusões ----------

    [ObservableProperty]
    private int _excludedRootCount;

    [ObservableProperty]
    private bool _rootExclusionsEnabled = true;

    [ObservableProperty]
    private string _templateName = string.Empty;

    // ---------- Destino ----------

    [ObservableProperty]
    private long? _destinationFreeBytes;

    [ObservableProperty]
    private bool _storeExists;

    // ---------- Execução ----------

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsIdle))]
    [NotifyCanExecuteChangedFor(nameof(StartCommand), nameof(CancelCommand), nameof(RefreshCommand))]
    private bool _isRunning;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(StartCommand))]
    private bool _canStart;

    [ObservableProperty]
    private string _commandPreview = string.Empty;

    public bool IsIdle => !IsRunning;

    public override Task OnNavigatedToAsync()
    {
        // Durante a execução a tela fica como está (o técnico pode navegar e voltar).
        if (IsRunning) return Task.CompletedTask;
        return LoadAsync(force: !_loaded);
    }

    [RelayCommand(CanExecute = nameof(IsIdle))]
    private Task Refresh() => LoadAsync(force: true);

    private Task LoadAsync(bool force) => RunBusyAsync(async () =>
    {
        await _presets.EnsureLoadedAsync();
        var options = _presets.Active?.ScanState ?? new ScanStateOptions();

        ApplyUserMode(options.Common.Users);
        TemplateName = options.UncondExcludeTemplate;
        RootExclusionsEnabled = options.UseRootExclusions;

        if (force)
        {
            var profilesTask = _profileProvider.GetProfilesAsync();
            var rootTask = _rootItemProvider.GetRootItemsAsync();
            _template = await _scanState.LoadExcludeTemplateAsync(options, CancellationToken.None);

            LoadUsers(await profilesTask, options.Common.Users);
            LoadRootItems(await rootTask);
            _loaded = true;
        }

        UpdateDestination();
        UpdateState();
    }, "Lendo perfis e a raiz do C:...");

    private void ApplyUserMode(UserSelection users)
    {
        UsesUserSelection = users.Mode == UserSelectionMode.Selected;
        UserModeText = users.Mode switch
        {
            UserSelectionMode.All => "O preset usa /all: todos os perfis entram. A seleção abaixo é só informativa.",
            UserSelectionMode.LastLogon => $"O preset usa /uel ({users.LastLogonDays ?? 0} dias). A seleção abaixo é só informativa.",
            _ => users.UseSidInCommand ? "Os marcados entram como /ui:<SID>." : "Os marcados entram como /ui:DOMINIO\\Usuario.",
        };
    }

    private void LoadUsers(IReadOnlyList<UserProfile> profiles, UserSelection users)
    {
        // Mantém a escolha do técnico ao atualizar; na primeira carga todos vêm marcados
        // (menos os que batem com os /ue extras do preset).
        var previous = Users.ToDictionary(u => u.Sid, u => u.IsSelected, StringComparer.OrdinalIgnoreCase);
        foreach (var user in Users) user.PropertyChanged -= OnUserChanged;
        Users.Clear();

        foreach (var profile in profiles.Where(p => !p.IsSystemAccount))
        {
            var selected = previous.TryGetValue(profile.Sid, out var was) ? was : !IsExcludedByPreset(profile, users);
            var row = new UserProfileRowViewModel(profile, selected);
            row.PropertyChanged += OnUserChanged;
            Users.Add(row);
        }

        _ = CalculateSizesAsync();
    }

    private static bool IsExcludedByPreset(UserProfile profile, UserSelection users) =>
        profile.AccountName is { } account && users.ExcludedAccounts.Any(pattern => AccountPattern.Matches(pattern, account));

    private async Task CalculateSizesAsync()
    {
        if (_sizeCancellation is not null) await _sizeCancellation.CancelAsync();
        var cancellation = _sizeCancellation = new CancellationTokenSource();
        var token = cancellation.Token;

        SizesPending = true;
        try
        {
            foreach (var user in Users.ToList())
            {
                // Um perfil por vez: o disco é o gargalo, não a CPU.
                user.SizeBytes = await _sizeCalculator.GetSizeAsync(user.ProfilePath, token);
                UpdateState();
            }
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception ex)
        {
            StatusMessage = $"Não foi possível calcular o tamanho dos perfis: {ex.Message}";
        }
        finally
        {
            if (ReferenceEquals(cancellation, _sizeCancellation)) SizesPending = false;
        }
    }

    private void LoadRootItems(IReadOnlyList<RootItem> items)
    {
        var previous = RootItems.ToDictionary(i => i.Name, i => i.IsSelected, StringComparer.OrdinalIgnoreCase);
        foreach (var item in RootItems) item.PropertyChanged -= OnRootChanged;
        RootItems.Clear();

        foreach (var item in items
                     .OrderBy(i => i.IsWindowsManaged)
                     .ThenByDescending(i => i.IsDirectory)
                     .ThenBy(i => i.Name, StringComparer.OrdinalIgnoreCase))
        {
            var selected = previous.TryGetValue(item.Name, out var was) ? was : _template?.IsExcludedByDefault(item) == true;
            var row = new RootItemViewModel(item, selected);
            row.PropertyChanged += OnRootChanged;
            RootItems.Add(row);
        }
    }

    private void OnUserChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(UserProfileRowViewModel.IsSelected)) UpdateState();
    }

    private void OnRootChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(RootItemViewModel.IsSelected)) UpdateState();
    }

    [RelayCommand]
    private void SelectAllUsers()
    {
        foreach (var user in Users) user.IsSelected = true;
    }

    [RelayCommand]
    private void ClearUsers()
    {
        foreach (var user in Users) user.IsSelected = false;
    }

    [RelayCommand]
    private void ResetRootItems()
    {
        foreach (var item in RootItems) item.IsSelected = item.CanSelect && _template?.IsExcludedByDefault(item.Item) == true;
    }

    [RelayCommand]
    private void ClearRootItems()
    {
        foreach (var item in RootItems) item.IsSelected = false;
    }

    [RelayCommand]
    private void EditOptions() => _navigator.NavigateTo<OptionsViewModel>();

    [RelayCommand]
    private void EditExclusions() => _navigator.NavigateTo<UncondExcludeViewModel>();

    [RelayCommand]
    private void OpenStore() => _shell.OpenFolder(StorePath);

    private void UpdateDestination()
    {
        try
        {
            var root = Path.GetPathRoot(StorePath);
            DestinationFreeBytes = root is null ? null : new DriveInfo(root).AvailableFreeSpace;
        }
        catch (Exception)
        {
            DestinationFreeBytes = null;
        }

        StoreExists = Directory.Exists(Path.Combine(StorePath, "USMT"));
    }

    /// <summary>Recalcula totais, verificações antes de executar e a prévia do comando.</summary>
    private void UpdateState()
    {
        var selectedUsers = Users.Where(u => u.IsSelected).ToList();
        SelectedUserCount = selectedUsers.Count;
        SelectedUsersSize = selectedUsers.Sum(u => u.SizeBytes ?? 0);
        ExcludedRootCount = RootItems.Count(i => i.IsSelected);

        var preset = _presets.Active;
        Checks.Clear();
        if (preset is null)
        {
            Checks.Add(new(StatusKind.Error, "Nenhum preset ativo."));
            CommandPreview = string.Empty;
            CanStart = false;
            return;
        }

        var request = BuildRequest(preset.ScanState);

        if (!_environment.BinariesFound)
            Checks.Add(new(StatusKind.Error, "scanstate.exe não encontrado na pasta shared."));
        if (!_environment.IsElevated)
            Checks.Add(new(StatusKind.Error, "Execute o USMT Gui como administrador."));
        if (UsesUserSelection && SelectedUserCount == 0)
            Checks.Add(new(StatusKind.Error, "Marque ao menos um usuário."));

        foreach (var issue in OptionsValidator.Validate(request.Options))
            Checks.Add(new(StatusKind.Error, issue.Message));

        if (StoreExists)
        {
            Checks.Add(preset.ScanState.Overwrite
                ? new(StatusKind.Warning, "Já existe um store deste computador. Ele será sobrescrito (/o).")
                : new(StatusKind.Error, "Já existe um store deste computador e o preset não usa /o."));
        }

        // Estimativa grosseira: o store comprimido costuma ser menor que os perfis.
        if (DestinationFreeBytes is { } free && SelectedUsersSize > free && preset.ScanState.Common.StoreType != StoreType.Hardlink)
            Checks.Add(new(StatusKind.Warning, $"Os perfis marcados somam {BytesConverter.Format(SelectedUsersSize)} e o destino tem {BytesConverter.Format(free)} livres."));

        if (Checks.All(c => c.Status != StatusKind.Error))
            Checks.Add(new(StatusKind.Ok, "Pronto para executar."));

        CanStart = Checks.All(c => c.Status != StatusKind.Error);

        try
        {
            CommandPreview = _scanState.Preview(request).DisplayString;
        }
        catch (Exception ex)
        {
            CommandPreview = $"Não foi possível montar o comando: {ex.Message}";
        }
    }

    private ScanStateRequest BuildRequest(ScanStateOptions options)
    {
        if (UsesUserSelection)
        {
            options = options with
            {
                Common = options.Common with
                {
                    Users = options.Common.Users with
                    {
                        IncludedSids = Users.Where(u => u.IsSelected).Select(u => u.Sid).ToList(),
                    },
                },
            };
        }

        // Contas já resolvidas na leitura do registro: evita consultar o domínio de novo.
        var known = Users
            .Where(u => u.Profile.AccountName is not null)
            .ToDictionary(u => u.Sid, u => u.Profile.AccountName!, StringComparer.OrdinalIgnoreCase);

        var exclusions = RootItems.Where(i => i.IsSelected).Select(i => i.Item).ToList();
        return new ScanStateRequest(options, _environment.ComputerName, exclusions, known, _presets.Active?.Name);
    }

    // ---------- Execução ----------

    [RelayCommand(CanExecute = nameof(CanRun))]
    private async Task StartAsync()
    {
        if (_presets.Active is not { } preset) return;

        var request = BuildRequest(preset.ScanState);
        var cancellation = _runCancellation = new CancellationTokenSource();
        var token = cancellation.Token;

        IsRunning = true;
        var observer = _monitor.Begin("ScanState");

        try
        {
            var run = await _scanState.RunAsync(request, observer, token);
            _monitor.Completed(run);
            await SaveSummaryAsync(new RunSummary(
                MigrationKind.ScanState, _monitor.StartedAt, run.Duration, run.ExitCode, _environment.ComputerName, _environment.ComputerName, run.LogFile));
        }
        catch (OperationCanceledException)
        {
            _monitor.Failed("Cancelado.", StatusKind.Warning, "ScanState cancelado.", "O store pode estar incompleto.");
        }
        catch (ValidationFailedException ex)
        {
            _monitor.Failed("Não iniciado.", StatusKind.Error, "Opções inválidas.", ex.Message);
        }
        catch (Exception ex)
        {
            _monitor.Failed("Falhou.", StatusKind.Error, "Falha ao executar o ScanState.", ex.Message);
        }
        finally
        {
            await _monitor.EndAsync();
            cancellation.Dispose();
            _runCancellation = null;
            IsRunning = false;
            UpdateDestination();
            UpdateState();
        }
    }

    private bool CanRun() => CanStart && !IsRunning && !_monitor.IsRunning;

    [RelayCommand(CanExecute = nameof(IsRunning))]
    private void Cancel()
    {
        if (_runCancellation is null) return;
        if (!_dialogs.Confirm("Cancelar ScanState", "Cancelar a captura em andamento? O store ficará incompleto.")) return;
        _monitor.SetPhase("Cancelando...");
        _runCancellation.Cancel();
    }

    /// <summary>Chamado ao fechar a janela: confirma e cancela a execução em andamento.</summary>
    public bool ConfirmClose()
    {
        if (!IsRunning) return true;
        if (!_dialogs.Confirm("ScanState em andamento", "Há um ScanState em andamento. Fechar vai cancelá-lo e o store ficará incompleto. Fechar mesmo assim?"))
            return false;

        _runCancellation?.Cancel();
        return true;
    }

    private async Task SaveSummaryAsync(RunSummary summary)
    {
        try
        {
            var state = await _stateStore.LoadAsync();
            await _stateStore.SaveAsync(state with { LastScanState = summary });
        }
        catch (Exception ex)
        {
            StatusMessage = $"Não foi possível salvar o resumo da execução: {ex.Message}";
        }
    }
}
