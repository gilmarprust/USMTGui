using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.DependencyInjection;
using UsmtGui.Application.Abstractions;
using UsmtGui.Wpf.Services;
using UsmtGui.Wpf.ViewModels.Pages;

namespace UsmtGui.Wpf.ViewModels;

/// <summary>
/// Janela principal: barra superior, menu lateral em árvore e a tela atual.
/// Navegação direta pelo menu, sem Voltar/Avançar.
/// </summary>
public sealed partial class ShellViewModel : ObservableObject
{
    private readonly IServiceProvider _services;
    private readonly IUsmtEnvironment _environment;
    private readonly IShellService _shell;
    private bool _syncingSelection;

    public ShellViewModel(
        IServiceProvider services,
        IUsmtEnvironment environment,
        INavigator navigator,
        IShellService shell,
        PresetState presets)
    {
        _services = services;
        _environment = environment;
        _shell = shell;
        Presets = presets;

        var configuration = new NavItemViewModel("Configuração", "Icon.Settings", typeof(ConfigurationViewModel))
            .Add("Presets", "Icon.List", typeof(PresetsViewModel))
            .Add("Opções", "Icon.Equalizer", typeof(OptionsViewModel))
            .Add("UncondExclude", "Icon.Folder", typeof(UncondExcludeViewModel))
            .Add("config.xml", "Icon.Page", typeof(ConfigXmlViewModel));

        NavItems =
        [
            new NavItemViewModel("Dashboard", "Icon.Home", typeof(DashboardViewModel)),
            new NavItemViewModel("ScanState", "Icon.Upload", typeof(ScanStateViewModel)),
            new NavItemViewModel("LoadState", "Icon.Download", typeof(LoadStateViewModel)),
            configuration,
            new NavItemViewModel("XMLs personalizados", "Icon.Code", typeof(CustomXmlViewModel)),
            new NavItemViewModel("Logs", "Icon.Report", typeof(LogsViewModel)),
        ];

        foreach (var item in NavItems.SelectMany(i => i.SelfAndDescendants()))
        {
            item.PropertyChanged += (sender, e) =>
            {
                if (e.PropertyName == nameof(NavItemViewModel.IsSelected) && sender is NavItemViewModel { IsSelected: true } selected)
                {
                    _ = ShowAsync(selected.PageType);
                }
            };
        }

        navigator.NavigationRequested += (_, pageType) => Select(pageType);
    }

    public ObservableCollection<NavItemViewModel> NavItems { get; }

    public PresetState Presets { get; }

    public string AppTitle => "USMT Gui";

    public string ComputerName => _environment.ComputerName;

    public string CurrentUser => _environment.CurrentUser;

    public bool IsElevated => _environment.IsElevated;

    public string AdminText => IsElevated ? "Administrador" : "Sem privilégio de administrador";

    public string BaseDirectory => _environment.Paths.BaseDirectory;

    public string Architecture => _environment.Architecture;

    public string AppVersion =>
        typeof(ShellViewModel).Assembly.GetName().Version is { } v ? $"v{v.Major}.{v.Minor}.{v.Build}" : string.Empty;

    [ObservableProperty]
    private PageViewModel? _currentPage;

    /// <summary>Preset ativo escolhido na barra superior.</summary>
    public string? ActivePresetName
    {
        get => Presets.ActiveName;
        set
        {
            if (value is null || value == Presets.ActiveName) return;
            _ = Presets.SetActiveAsync(value);
        }
    }

    [RelayCommand]
    private async Task LoadAsync()
    {
        await Presets.EnsureLoadedAsync();
        Presets.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(PresetState.ActiveName)) OnPropertyChanged(nameof(ActivePresetName));
        };

        // Ao salvar, o preset é substituído na lista e o ComboBox perde a seleção: ressincroniza.
        Presets.PresetsChanged += (_, _) => OnPropertyChanged(nameof(ActivePresetName));
        OnPropertyChanged(nameof(ActivePresetName));
        Select(typeof(DashboardViewModel));
    }

    [RelayCommand]
    private void OpenBaseFolder() => _shell.OpenFolder(_environment.Paths.BaseDirectory);

    [RelayCommand]
    private async Task RefreshAsync()
    {
        if (CurrentPage is not null) await CurrentPage.OnNavigatedToAsync();
    }

    private void Select(Type pageType)
    {
        var item = NavItems.SelectMany(i => i.SelfAndDescendants()).FirstOrDefault(i => i.PageType == pageType);
        if (item is null) return;

        if (item.IsSelected)
        {
            _ = ShowAsync(pageType);
            return;
        }

        // Garante que o grupo pai esteja aberto para o item ficar visível.
        foreach (var parent in NavItems.Where(p => p.Children.Contains(item))) parent.IsExpanded = true;

        _syncingSelection = true;
        foreach (var other in NavItems.SelectMany(i => i.SelfAndDescendants())) other.IsSelected = false;
        _syncingSelection = false;
        item.IsSelected = true;
    }

    private async Task ShowAsync(Type? pageType)
    {
        if (_syncingSelection || pageType is null) return;

        var page = (PageViewModel)_services.GetRequiredService(pageType);
        CurrentPage = page;
        try
        {
            await page.OnNavigatedToAsync();
        }
        catch (Exception ex)
        {
            page.StatusMessage = $"Erro: {ex.Message}";
        }
    }
}
