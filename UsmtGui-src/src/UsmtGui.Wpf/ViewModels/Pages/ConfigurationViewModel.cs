using CommunityToolkit.Mvvm.Input;
using UsmtGui.Application.Abstractions;
using UsmtGui.Wpf.Services;

namespace UsmtGui.Wpf.ViewModels.Pages;

/// <summary>Visão geral da Configuração, com atalhos para as subtelas.</summary>
public sealed partial class ConfigurationViewModel(INavigator navigator, PresetState presets, IUsmtEnvironment environment) : PageViewModel
{
    public override string Title => "Configuração";

    public override string IconKey => "Icon.Settings";

    public override string Subtitle => "Presets, opções do ScanState/LoadState, exclusões da raiz e config.xml.";

    public PresetState Presets => presets;

    public IUsmtEnvironment Environment => environment;

    public override Task OnNavigatedToAsync() => presets.EnsureLoadedAsync();

    [RelayCommand]
    private void GoTo(string? page)
    {
        switch (page)
        {
            case "Presets": navigator.NavigateTo<PresetsViewModel>(); break;
            case "Options": navigator.NavigateTo<OptionsViewModel>(); break;
            case "Uncond": navigator.NavigateTo<UncondExcludeViewModel>(); break;
            case "Config": navigator.NavigateTo<ConfigXmlViewModel>(); break;
        }
    }
}
