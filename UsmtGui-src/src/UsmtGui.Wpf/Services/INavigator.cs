using UsmtGui.Wpf.ViewModels;

namespace UsmtGui.Wpf.Services;

/// <summary>Navegação direta entre telas (menu lateral e atalhos). Não há histórico Voltar/Avançar.</summary>
public interface INavigator
{
    event EventHandler<Type>? NavigationRequested;

    void NavigateTo<TPage>() where TPage : PageViewModel;
}

public sealed class Navigator : INavigator
{
    public event EventHandler<Type>? NavigationRequested;

    public void NavigateTo<TPage>() where TPage : PageViewModel => NavigationRequested?.Invoke(this, typeof(TPage));
}
