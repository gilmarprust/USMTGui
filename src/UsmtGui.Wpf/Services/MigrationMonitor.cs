using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Windows.Data;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using UsmtGui.Application.Abstractions;
using UsmtGui.Application.Progress;
using UsmtGui.Application.Services;
using UsmtGui.Application.Workspace;
using UsmtGui.Domain.Migration;
using UsmtGui.Wpf.ViewModels;

namespace UsmtGui.Wpf.Services;

/// <summary>
/// Progresso e log da execução em andamento (ScanState ou LoadState), mostrados no rodapé
/// global da janela. As telas iniciam/encerram a execução; o rodapé só exibe.
/// </summary>
public sealed partial class MigrationMonitor : ObservableObject
{
    private const int MaxLogLines = 5000;

    private readonly IUsmtEnvironment _environment;
    private readonly IShellService _shell;
    private readonly TimeProvider _time;
    private CancellationTokenSource? _clockStop;
    private Task _clock = Task.CompletedTask;
    private DateTimeOffset _startedAt;

    public MigrationMonitor(IUsmtEnvironment environment, IShellService shell, TimeProvider time)
    {
        _environment = environment;
        _shell = shell;
        _time = time;
        LogView = CollectionViewSource.GetDefaultView(LogLines);
        LogView.Filter = o => !OnlyProblems || o is LogLine { Level: not LogLevel.Info };
        RefreshCmTrace();
    }

    /// <summary>Log do USMT em tempo real (o mesmo arquivo do /l, lido conforme é escrito).</summary>
    public ObservableCollection<LogLine> LogLines { get; } = [];

    public ICollectionView LogView { get; }

    /// <summary>"ScanState" ou "LoadState" (vazio antes da primeira execução).</summary>
    [ObservableProperty]
    private string _operation = string.Empty;

    [ObservableProperty]
    private bool _isRunning;

    [ObservableProperty]
    private double _percent;

    [ObservableProperty]
    private string _phase = "Nenhuma execução em andamento.";

    [ObservableProperty]
    private string _elapsedText = "00:00:00";

    [ObservableProperty]
    private StatusLine? _result;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(OpenLogCommand))]
    private string? _currentLogFile;

    /// <summary>CMTrace.exe encontrado (shared, Logs ou raiz); sem ele, o log abre no Notepad.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(OpenLogText), nameof(OpenLogToolTip))]
    private bool _hasCmTrace;

    public string OpenLogText => HasCmTrace ? "Abrir no CMTrace" : "Abrir no Notepad";

    public string OpenLogToolTip => HasCmTrace
        ? "Abre o log desta execução no CMTrace.exe"
        : "CMTrace.exe não encontrado: abre o log desta execução no Notepad";

    /// <summary>Procura o CMTrace.exe de novo (pode ter sido copiado com o app aberto).</summary>
    public void RefreshCmTrace() => HasCmTrace = CmTraceLocator.Find(_environment.Paths) is not null;

    partial void OnCurrentLogFileChanged(string? value) => RefreshCmTrace();

    [ObservableProperty]
    private int _warningCount;

    [ObservableProperty]
    private int _errorCount;

    /// <summary>Filtro do visualizador: só avisos e erros.</summary>
    [ObservableProperty]
    private bool _onlyProblems;

    /// <summary>Rola o log até a última linha conforme chega (como o CMTrace).</summary>
    [ObservableProperty]
    private bool _followLog = true;

    /// <summary>A view usa para rolar até o fim quando "Acompanhar" está ligado.</summary>
    public event EventHandler? LogAppended;

    partial void OnOnlyProblemsChanged(bool value) => LogView.Refresh();

    /// <summary>
    /// Zera o painel e devolve o observador da execução. Precisa ser chamado na thread da UI
    /// (os Progress&lt;T&gt; publicam no Dispatcher).
    /// </summary>
    public MigrationObserver Begin(string operation)
    {
        Operation = operation;
        IsRunning = true;
        ClearLog();
        Percent = 0;
        Phase = "Iniciando...";
        Result = null;
        CurrentLogFile = null;
        _startedAt = _time.GetLocalNow();
        _clockStop = new CancellationTokenSource();
        _clock = RunClockAsync(_clockStop.Token);

        return new MigrationObserver(
            Output: new Progress<ProcessOutputLine>(OnConsoleLine),
            Progress: new Progress<ProgressUpdate>(OnProgress),
            Started: new Progress<MigrationRunStarted>(s => CurrentLogFile = s.LogFile),
            Log: new Progress<IReadOnlyList<LogLine>>(AddLogLines));
    }

    public DateTimeOffset StartedAt => _startedAt;

    public void Completed(MigrationRunResult run)
    {
        if (run.Succeeded) Percent = 100;
        Phase = run.Succeeded ? "Concluído." : "Terminou com erro.";
        var status = run.ExitCode switch
        {
            UsmtExitCode.Success => StatusKind.Ok,
            UsmtExitCode.CompletedWithNonFatalErrors => StatusKind.Warning,
            _ => StatusKind.Error,
        };
        var detail = $"Código {run.ExitCode} · duração {run.Duration:hh\\:mm\\:ss} · {WarningCount} aviso(s), {ErrorCount} erro(s) no log";
        if (!run.Succeeded && MainError() is { } error) detail += $" · Causa provável: {error}";
        Result = new StatusLine(status, run.Message, detail);
    }

    public void Failed(string phase, StatusKind status, string text, string? detail)
    {
        Phase = phase;
        Result = new StatusLine(status, text, detail);
    }

    public void SetPhase(string phase) => Phase = phase;

    public async Task EndAsync()
    {
        if (_clockStop is not null)
        {
            await _clockStop.CancelAsync();
            await _clock;
            _clockStop.Dispose();
            _clockStop = null;
        }

        IsRunning = false;
    }

    /// <summary>Abre o log no CMTrace.exe (pasta shared, Logs ou raiz); sem ele, no Notepad.</summary>
    [RelayCommand(CanExecute = nameof(HasLog))]
    private void OpenLog()
    {
        if (CurrentLogFile is not { } log) return;
        if (CmTraceLocator.Find(_environment.Paths) is { } cmTrace) _shell.OpenWith(cmTrace, log);
        else _shell.OpenWith("notepad.exe", log);
        RefreshCmTrace();
    }

    private bool HasLog() => CurrentLogFile is not null;

    [RelayCommand]
    private void ClearLog()
    {
        LogLines.Clear();
        WarningCount = 0;
        ErrorCount = 0;
    }

    /// <summary>Erro mais útil do log: o primeiro com exceção (ex.: XML ou DLL não carregada); senão, o último erro.</summary>
    private string? MainError()
    {
        var errors = LogLines.Where(l => l.Level == LogLevel.Error).ToList();
        var line = errors.FirstOrDefault(l => l.Text.Contains("exception", StringComparison.OrdinalIgnoreCase)) ?? errors.LastOrDefault();
        if (line is null) return null;

        // Tira data, nível e código: "2026-12-01 16:32:54, Error [0x08055d] Mensagem".
        var bracket = line.Text.IndexOf("] ", StringComparison.Ordinal);
        return bracket >= 0 ? line.Text[(bracket + 2)..].Trim() : line.Text;
    }

    private async Task RunClockAsync(CancellationToken token)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(1), _time);
        try
        {
            while (await timer.WaitForNextTickAsync(token))
                ElapsedText = (_time.GetLocalNow() - _startedAt).ToString(@"hh\:mm\:ss");
        }
        catch (OperationCanceledException)
        {
        }

        ElapsedText = (_time.GetLocalNow() - _startedAt).ToString(@"hh\:mm\:ss");
    }

    /// <summary>O console repete o que vai para o log; só os erros (stderr) entram no visualizador.</summary>
    private void OnConsoleLine(ProcessOutputLine line)
    {
        if (line.IsError && !string.IsNullOrWhiteSpace(line.Text))
            AddLogLines([new LogLine(line.Text, LogLevel.Error)]);
    }

    private void AddLogLines(IReadOnlyList<LogLine> lines)
    {
        foreach (var line in lines)
        {
            LogLines.Add(line);
            if (line.Level == LogLevel.Warning) WarningCount++;
            else if (line.Level == LogLevel.Error) ErrorCount++;
        }

        while (LogLines.Count > MaxLogLines) LogLines.RemoveAt(0);
        LogAppended?.Invoke(this, EventArgs.Empty);
    }

    private void OnProgress(ProgressUpdate update)
    {
        if (update.Percentage is { } percent)
        {
            Percent = Math.Clamp(percent, 0, 100);
            return;
        }

        if (update.IsPhase) Phase = DescribePhase(update.Value);
    }

    private static string DescribePhase(string phase) => phase.Trim() switch
    {
        "Initializing" => "Inicializando...",
        "Scanning" => "Analisando o computador...",
        "Collecting" => "Coletando dados...",
        "Saving" => "Gravando no store...",
        "Estimating" => "Estimando tamanho...",
        "Applying" => "Aplicando no computador...",
        var other => other,
    };
}
