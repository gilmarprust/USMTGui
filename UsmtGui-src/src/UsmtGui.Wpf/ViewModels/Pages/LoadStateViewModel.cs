using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using UsmtGui.Application.Abstractions;
using UsmtGui.Application.Services;
using UsmtGui.Application.Validation;
using UsmtGui.Application.Workspace;
using UsmtGui.Domain.Options;
using UsmtGui.Domain.Users;
using UsmtGui.Wpf.Converters;
using UsmtGui.Wpf.Services;

namespace UsmtGui.Wpf.ViewModels.Pages;

/// <summary>Usuário gravado no store, na lista do LoadState.</summary>
public sealed partial class StoreUserRowViewModel(StoreUser user, string kind, bool existsHere, bool selected) : ObservableObject
{
    public StoreUser User { get; } = user;

    public string Name => User.DisplayName;

    public string Sid => User.Sid;

    public string ProfilePath => User.ProfilePath ?? "Pasta do perfil desconhecida";

    /// <summary>Domínio, Local (conta do computador de origem) ou Serviço.</summary>
    public string Kind { get; } = kind;

    public bool IsLocal => Kind == "Local";

    /// <summary>O perfil (mesmo SID) já existe neste computador: o LoadState mescla os dados.</summary>
    public bool ExistsHere { get; } = existsHere;

    [ObservableProperty]
    private bool _isSelected = selected;

    /// <summary>Restaurar em outra conta (/mu:origem:destino). Vazio: mesma conta.</summary>
    [ObservableProperty]
    private string _targetAccount = string.Empty;
}

/// <summary>
/// Tela do LoadState: escolha do store (uma pasta por computador em STORE), dos usuários gravados
/// nele e execução assíncrona com progresso e log no rodapé global.
/// </summary>
public sealed partial class LoadStateViewModel : PageViewModel
{
    private readonly IUsmtEnvironment _environment;
    private readonly LoadStateService _loadState;
    private readonly IWorkspaceCatalog _catalog;
    private readonly IUserProfileProvider _profileProvider;
    private readonly IAppStateStore _stateStore;
    private readonly PresetState _presets;
    private readonly INavigator _navigator;
    private readonly IDialogService _dialogs;
    private readonly IShellService _shell;
    private readonly MigrationMonitor _monitor;

    private IReadOnlyList<UserProfile> _localProfiles = [];
    private CancellationTokenSource? _runCancellation;
    private CancellationTokenSource? _contentsCancellation;
    private StoreContents _contents = StoreContents.Empty;
    private bool _loaded;

    public LoadStateViewModel(
        IUsmtEnvironment environment,
        LoadStateService loadState,
        IWorkspaceCatalog catalog,
        IUserProfileProvider profileProvider,
        IAppStateStore stateStore,
        PresetState presets,
        INavigator navigator,
        IDialogService dialogs,
        IShellService shell,
        MigrationMonitor monitor)
    {
        _environment = environment;
        _loadState = loadState;
        _catalog = catalog;
        _profileProvider = profileProvider;
        _stateStore = stateStore;
        _presets = presets;
        _navigator = navigator;
        _dialogs = dialogs;
        _shell = shell;
        _monitor = monitor;

        // Uma execução por vez: ScanState em andamento bloqueia o botão daqui.
        _monitor.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(MigrationMonitor.IsRunning)) StartCommand.NotifyCanExecuteChanged();
        };
    }

    public override string Title => "LoadState";

    public override string IconKey => "Icon.Download";

    public override string Subtitle => "Restauração de um store do HD externo neste computador.";

    public PresetState Presets => _presets;

    public string ComputerName => _environment.ComputerName;

    public ObservableCollection<StoreInfo> Stores { get; } = [];

    public ObservableCollection<StoreUserRowViewModel> Users { get; } = [];

    public ObservableCollection<StatusLine> Checks { get; } = [];

    // ---------- Store ----------

    [ObservableProperty]
    private StoreInfo? _selectedStore;

    [ObservableProperty]
    private string _storeDetails = string.Empty;

    // ---------- Usuários ----------

    [ObservableProperty]
    private int _selectedUserCount;

    [ObservableProperty]
    private string _userModeText = string.Empty;

    /// <summary>Falso quando não deu para saber quem está no store (o LoadState restaura todos).</summary>
    [ObservableProperty]
    private bool _usersKnown;

    [ObservableProperty]
    private bool _usesUserSelection = true;

    // ---------- Destino ----------

    [ObservableProperty]
    private long? _systemDriveFreeBytes;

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

    public string LogDirectory => SelectedStore is { } store ? _loadState.LogDirectory(store.Name) : _environment.Paths.LogsDirectory;

    public override Task OnNavigatedToAsync()
    {
        if (IsRunning) return Task.CompletedTask;
        return LoadAsync(force: !_loaded);
    }

    [RelayCommand(CanExecute = nameof(IsIdle))]
    private Task Refresh() => LoadAsync(force: true);

    private Task LoadAsync(bool force) => RunBusyAsync(async () =>
    {
        await _presets.EnsureLoadedAsync();
        ApplyUserMode(_presets.Active?.LoadState.Common.Users ?? new UserSelection());

        if (force)
        {
            var profilesTask = _profileProvider.GetProfilesAsync();
            var previous = SelectedStore?.Name;
            var stores = await _catalog.GetStoresAsync();
            Stores.Clear();
            foreach (var store in stores) Stores.Add(store);

            _localProfiles = await profilesTask;
            _loaded = true;

            // Mesmo PC formatado: o store com o nome deste computador vem primeiro.
            var next = stores.FirstOrDefault(s => s.Name == previous)
                ?? stores.FirstOrDefault(s => string.Equals(s.Name, _environment.ComputerName, StringComparison.OrdinalIgnoreCase) && s.HasMigrationData)
                ?? stores.FirstOrDefault(s => s.HasMigrationData)
                ?? stores.FirstOrDefault();

            // Stores.Clear() zera a seleção do ListBox: define de novo e relê os usuários.
            _suppressStoreReload = true;
            SelectedStore = next;
            _suppressStoreReload = false;
            await LoadStoreContentsAsync(next);
        }

        UpdateDestination();
        UpdateState();
    }, "Lendo stores...");

    private bool _suppressStoreReload;

    partial void OnSelectedStoreChanged(StoreInfo? value)
    {
        OnPropertyChanged(nameof(LogDirectory));
        if (!_suppressStoreReload) _ = LoadStoreContentsAsync(value);
    }

    private async Task LoadStoreContentsAsync(StoreInfo? store)
    {
        if (_contentsCancellation is not null) await _contentsCancellation.CancelAsync();
        var cancellation = _contentsCancellation = new CancellationTokenSource();

        try
        {
            var contents = store is null ? StoreContents.Empty : await _loadState.GetStoreContentsAsync(store.Name, cancellation.Token);
            if (!ReferenceEquals(cancellation, _contentsCancellation)) return;
            _contents = contents;
            LoadUsers(store);
        }
        catch (OperationCanceledException)
        {
            return;
        }
        catch (Exception ex)
        {
            _contents = StoreContents.Empty;
            LoadUsers(store);
            StatusMessage = $"Não foi possível ler os usuários do store: {ex.Message}";
        }

        UpdateState();
    }

    private void ApplyUserMode(UserSelection users)
    {
        UsesUserSelection = users.Mode == UserSelectionMode.Selected;
        UserModeText = users.Mode switch
        {
            UserSelectionMode.All => "O preset usa /all: todos os usuários do store são restaurados.",
            UserSelectionMode.LastLogon => $"O preset usa /uel ({users.LastLogonDays ?? 0} dias).",
            _ => users.UseSidInCommand ? "Os marcados entram como /ui:<SID>." : "Os marcados entram como /ui:DOMINIO\\Usuario.",
        };
    }

    private void LoadUsers(StoreInfo? store)
    {
        var previous = Users.ToDictionary(u => u.Sid, u => (u.IsSelected, u.TargetAccount), StringComparer.OrdinalIgnoreCase);
        foreach (var user in Users) user.PropertyChanged -= OnUserChanged;
        Users.Clear();

        UsersKnown = _contents.Source != StoreUsersSource.Unknown;
        StoreDetails = DescribeStore(store);

        var sourceComputer = _contents.Manifest?.ComputerName ?? store?.Name;
        var localSids = _localProfiles.Select(p => p.Sid).ToHashSet(StringComparer.OrdinalIgnoreCase);

        foreach (var user in _contents.Users)
        {
            var kind = user.Domain switch
            {
                "NT SERVICE" or "NT AUTHORITY" => "Serviço",
                { } domain when string.Equals(domain, sourceComputer, StringComparison.OrdinalIgnoreCase) => "Local",
                null => "Desconhecido",
                _ => "Domínio",
            };

            var selected = previous.TryGetValue(user.Sid, out var was) ? was.IsSelected : kind != "Serviço";
            var row = new StoreUserRowViewModel(user, kind, localSids.Contains(user.Sid), selected);
            if (previous.TryGetValue(user.Sid, out var old)) row.TargetAccount = old.TargetAccount;
            row.PropertyChanged += OnUserChanged;
            Users.Add(row);
        }
    }

    private string DescribeStore(StoreInfo? store)
    {
        if (store is null) return string.Empty;
        var parts = new List<string>();
        if (_contents.Manifest is { } manifest)
        {
            parts.Add($"ScanState de {manifest.CreatedAt.LocalDateTime:dd/MM/yyyy HH:mm}");
            if (manifest.PresetName is { } preset) parts.Add($"preset {preset}");
            if (manifest.Encrypted) parts.Add("criptografado");
        }

        parts.Add(_contents.Source switch
        {
            StoreUsersSource.Manifest => "usuários lidos do StoreInfo.json",
            StoreUsersSource.ScanStateLog => $"usuários lidos do log {Path.GetFileName(_contents.SourceFile)}",
            _ => "usuários não identificados (sem log do ScanState em Logs)",
        });
        return string.Join(" · ", parts);
    }

    private void OnUserChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(StoreUserRowViewModel.IsSelected) or nameof(StoreUserRowViewModel.TargetAccount)) UpdateState();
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
    private void OpenStoreFolder() => _shell.OpenFolder(SelectedStore?.FullPath ?? _environment.Paths.StoreRootDirectory);

    [RelayCommand]
    private void OpenLogFolder() => _shell.OpenFolder(Directory.Exists(LogDirectory) ? LogDirectory : _environment.Paths.LogsDirectory);

    [RelayCommand]
    private void EditOptions() => _navigator.NavigateTo<OptionsViewModel>();

    private void UpdateDestination()
    {
        try
        {
            var root = Path.GetPathRoot(Environment.GetFolderPath(Environment.SpecialFolder.Windows));
            SystemDriveFreeBytes = string.IsNullOrEmpty(root) ? null : new DriveInfo(root).AvailableFreeSpace;
        }
        catch (Exception)
        {
            SystemDriveFreeBytes = null;
        }
    }

    /// <summary>Recalcula verificações e a prévia do comando.</summary>
    private void UpdateState()
    {
        var selectedUsers = Users.Where(u => u.IsSelected).ToList();
        SelectedUserCount = selectedUsers.Count;

        Checks.Clear();
        var preset = _presets.Active;
        if (preset is null)
        {
            Checks.Add(new(StatusKind.Error, "Nenhum preset ativo."));
            CommandPreview = string.Empty;
            CanStart = false;
            return;
        }

        var load = preset.LoadState;
        if (!File.Exists(_environment.Paths.LoadStateExe))
            Checks.Add(new(StatusKind.Error, "loadstate.exe não encontrado na pasta shared."));
        if (!_environment.IsElevated)
            Checks.Add(new(StatusKind.Error, "Execute o USMT Gui como administrador."));

        if (SelectedStore is not { } store)
        {
            Checks.Add(new(StatusKind.Error, "Nenhum store selecionado. Execute o ScanState no computador de origem."));
        }
        else
        {
            if (!store.HasMigrationData)
                Checks.Add(new(StatusKind.Error, $"A pasta {store.Name} não tem dados do USMT (USMT\\USMT.MIG)."));

            if (!string.Equals(store.Name, _environment.ComputerName, StringComparison.OrdinalIgnoreCase))
                Checks.Add(new(StatusKind.Info, $"Store de {store.Name} será restaurado em {_environment.ComputerName}."));

            if (SystemDriveFreeBytes is { } free && store.SizeBytes > free)
                Checks.Add(new(StatusKind.Warning, $"O store tem {BytesConverter.Format(store.SizeBytes)} e o disco do Windows tem {BytesConverter.Format(free)} livres."));
        }

        if (UsesUserSelection && SelectedStore is not null)
        {
            if (!UsersKnown)
                Checks.Add(new(StatusKind.Warning, "Não foi possível identificar os usuários do store: o LoadState vai restaurar todos (/all)."));
            else if (SelectedUserCount == 0)
                Checks.Add(new(StatusKind.Error, "Marque ao menos um usuário."));
        }

        var localMissing = selectedUsers.Where(u => u.IsLocal && !u.ExistsHere).Select(u => u.User.UserName).ToList();
        if (localMissing.Count > 0 && !load.CreateLocalAccounts)
            Checks.Add(new(StatusKind.Warning, $"Conta(s) local(is) da origem: {string.Join(", ", localMissing)}. Sem /lac no preset, só são restauradas se já existirem aqui."));

        var encrypted = _contents.Manifest?.Encrypted;
        if (encrypted == true && !load.Common.Encryption.Enabled)
            Checks.Add(new(StatusKind.Error, "O store foi gravado com criptografia. Configure /decrypt e a chave no preset."));
        else if (encrypted == false && load.Common.Encryption.Enabled)
            Checks.Add(new(StatusKind.Warning, "O preset usa /decrypt, mas o store foi gravado sem criptografia."));

        var request = BuildRequest(load);
        foreach (var issue in OptionsValidator.Validate(request.Options))
            Checks.Add(new(StatusKind.Error, issue.Message));

        if (load.Common.MigrationXmlFiles.Any(f => Path.GetFileName(f).Equals("MigAppData.xml", StringComparison.OrdinalIgnoreCase)))
            Checks.Add(new(StatusKind.Info, "MigAppData.xml: o AppData fica no store como backup e não é restaurado (NeverRestore)."));

        if (Checks.All(c => c.Status != StatusKind.Error))
            Checks.Add(new(StatusKind.Ok, "Pronto para executar."));

        CanStart = Checks.All(c => c.Status != StatusKind.Error);

        try
        {
            CommandPreview = _loadState.Preview(request).DisplayString;
        }
        catch (Exception ex)
        {
            CommandPreview = $"Não foi possível montar o comando: {ex.Message}";
        }
    }

    private LoadStateRequest BuildRequest(LoadStateOptions options)
    {
        var selected = Users.Where(u => u.IsSelected).ToList();

        if (UsesUserSelection)
        {
            var users = UsersKnown
                ? options.Common.Users with { IncludedSids = selected.Select(u => u.Sid).ToList() }
                : options.Common.Users with { Mode = UserSelectionMode.All };
            options = options with { Common = options.Common with { Users = users } };
        }

        // "Restaurar como": /mu:DOMINIO\Antigo:DOMINIO\Novo, além dos mapeamentos fixos do preset.
        var moves = selected
            .Where(u => !string.IsNullOrWhiteSpace(u.TargetAccount) && u.User.Account is not null)
            .Select(u => new AccountMapping(u.User.Account!, u.TargetAccount.Trim()))
            .ToList();
        if (moves.Count > 0) options = options with { MoveUsers = [.. options.MoveUsers, .. moves] };

        var accounts = Users
            .Where(u => u.User.Account is not null)
            .ToDictionary(u => u.Sid, u => u.User.Account!, StringComparer.OrdinalIgnoreCase);

        return new LoadStateRequest(options, SelectedStore?.Name ?? "<COMPUTADOR>", accounts);
    }

    // ---------- Execução ----------

    [RelayCommand(CanExecute = nameof(CanRun))]
    private async Task StartAsync()
    {
        if (_presets.Active is not { } preset || SelectedStore is not { } store) return;

        var request = BuildRequest(preset.LoadState);
        var cancellation = _runCancellation = new CancellationTokenSource();
        var token = cancellation.Token;

        IsRunning = true;
        var observer = _monitor.Begin("LoadState");

        try
        {
            var run = await _loadState.RunAsync(request, observer, token);
            _monitor.Completed(run);
            await SaveSummaryAsync(new RunSummary(
                MigrationKind.LoadState, _monitor.StartedAt, run.Duration, run.ExitCode, store.Name, _environment.ComputerName, run.LogFile));
        }
        catch (OperationCanceledException)
        {
            _monitor.Failed("Cancelado.", StatusKind.Warning, "LoadState cancelado.", "Parte dos dados pode já ter sido aplicada neste computador.");
        }
        catch (ValidationFailedException ex)
        {
            _monitor.Failed("Não iniciado.", StatusKind.Error, "Opções inválidas.", ex.Message);
        }
        catch (Exception ex)
        {
            _monitor.Failed("Falhou.", StatusKind.Error, "Falha ao executar o LoadState.", ex.Message);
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
        if (!_dialogs.Confirm("Cancelar LoadState", "Cancelar a restauração em andamento? Parte dos dados pode já ter sido aplicada.")) return;
        _monitor.SetPhase("Cancelando...");
        _runCancellation.Cancel();
    }

    /// <summary>Chamado ao fechar a janela: confirma e cancela a execução em andamento.</summary>
    public bool ConfirmClose()
    {
        if (!IsRunning) return true;
        if (!_dialogs.Confirm("LoadState em andamento", "Há um LoadState em andamento. Fechar vai cancelá-lo e a restauração ficará incompleta. Fechar mesmo assim?"))
            return false;

        _runCancellation?.Cancel();
        return true;
    }

    private async Task SaveSummaryAsync(RunSummary summary)
    {
        try
        {
            var state = await _stateStore.LoadAsync();
            await _stateStore.SaveAsync(state with { LastLoadState = summary });
        }
        catch (Exception ex)
        {
            StatusMessage = $"Não foi possível salvar o resumo da execução: {ex.Message}";
        }
    }
}
