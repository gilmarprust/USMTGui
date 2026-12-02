using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Threading;
using Microsoft.Extensions.DependencyInjection;
using UsmtGui.Application.Abstractions;
using UsmtGui.Application.Workspace;
using UsmtGui.Infrastructure;
using UsmtGui.Wpf.Services;
using UsmtGui.Wpf.ViewModels;
using UsmtGui.Wpf.ViewModels.Pages;
using UsmtGui.Wpf.Views;

namespace UsmtGui.Wpf;

public partial class App
{
    private const string SetupExeName = "UsmtGui.Setup.exe";

    private ServiceProvider? _services;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        DispatcherUnhandledException += OnUnhandledException;

        // O app fica em runtime\UsmtGui.App.exe (aberto pelo UsmtGui.exe da raiz). A raiz portable é a pasta acima.
        // No single-file, AppContext.BaseDirectory é a pasta real do exe, não a temporária.
        var baseDirectory = ResolveBaseDirectory(AppContext.BaseDirectory);

        var services = new ServiceCollection();
        services.AddUsmtGui(baseDirectory);

        services.AddSingleton<INavigator, Navigator>();
        services.AddSingleton<IDialogService, DialogService>();
        services.AddSingleton<IShellService, ShellService>();
        services.AddSingleton<PresetState>();
        services.AddSingleton<MigrationMonitor>();

        // Telas são singletons: mantêm o estado (filtros, edição em andamento) ao trocar pelo menu.
        services.AddSingleton<DashboardViewModel>();
        services.AddSingleton<ScanStateViewModel>();
        services.AddSingleton<LoadStateViewModel>();
        services.AddSingleton<ConfigurationViewModel>();
        services.AddSingleton<PresetsViewModel>();
        services.AddSingleton<OptionsViewModel>();
        services.AddSingleton<UncondExcludeViewModel>();
        services.AddSingleton<ConfigXmlViewModel>();
        services.AddSingleton<CustomXmlViewModel>();
        services.AddSingleton<LogsViewModel>();

        services.AddSingleton<ShellViewModel>();
        services.AddSingleton<ShellWindow>();
        _services = services.BuildServiceProvider();

        // Repositório recém-clonado ou HD novo: cria STORE, Logs e a pasta de configuração que faltarem,
        // para não depender da primeira execução do ScanState.
        var failures = WorkspaceFolders.Ensure(
            _services.GetRequiredService<IUsmtEnvironment>().Paths,
            _services.GetRequiredService<IFileSystem>());
        if (failures.Count > 0)
        {
            MessageBox.Show(
                "Não foi possível criar as pastas de trabalho:\n\n" + string.Join("\n", failures),
                "USMT Gui", MessageBoxButton.OK, MessageBoxImage.Warning);
        }

        // Sem scanstate.exe/loadstate.exe: oferece o assistente (runtime\UsmtGui.Setup.exe), que baixa o USMT do ADK.
        if (OfferSetupWhenUsmtMissing(baseDirectory, _services.GetRequiredService<IUsmtEnvironment>()))
        {
            Shutdown();
            return;
        }

        var window = _services.GetRequiredService<ShellWindow>();
        MainWindow = window;
        window.Show();
    }

    private static string ResolveBaseDirectory(string exeDirectory)
    {
        var folder = Path.GetFullPath(exeDirectory).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        return string.Equals(Path.GetFileName(folder), "runtime", StringComparison.OrdinalIgnoreCase)
            ? Path.GetDirectoryName(folder)!
            : folder;
    }

    private static bool OfferSetupWhenUsmtMissing(string baseDirectory, IUsmtEnvironment environment)
    {
        var setup = Path.Combine(baseDirectory, "runtime", SetupExeName);
        if (environment.BinariesFound || !File.Exists(setup)) return false;

        var answer = MessageBox.Show(
            $"O USMT não foi encontrado (scanstate.exe e loadstate.exe em shared\\{environment.Architecture}).\n\n" +
            "Abrir o assistente para baixar os binários do Windows ADK e colocá-los na pasta?\n\n" +
            "Sim: abre o assistente.  Não: continua no USMT Gui sem o USMT.",
            "USMT Gui", MessageBoxButton.YesNo, MessageBoxImage.Warning);
        if (answer != MessageBoxResult.Yes) return false;

        try
        {
            using var _ = Process.Start(new ProcessStartInfo(setup, "/setup") { UseShellExecute = true, WorkingDirectory = baseDirectory });
            return true;
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Não foi possível abrir o {SetupExeName}.\n\n{ex.Message}", "USMT Gui", MessageBoxButton.OK, MessageBoxImage.Error);
            return false;
        }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _services?.Dispose();
        base.OnExit(e);
    }

    private void OnUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        // Mantém a aplicação aberta: um erro numa tela não pode fechar a migração em andamento.
        _services?.GetService<IDialogService>()?.ShowError("USMT Gui", e.Exception.Message);
        e.Handled = true;
    }
}
