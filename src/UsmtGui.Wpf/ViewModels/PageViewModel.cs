using CommunityToolkit.Mvvm.ComponentModel;

namespace UsmtGui.Wpf.ViewModels;

public enum StatusKind
{
    Unknown,
    Ok,
    Info,
    Warning,
    Error,
}

/// <summary>Base das telas mostradas na área principal do shell.</summary>
public abstract partial class PageViewModel : ObservableObject
{
    public abstract string Title { get; }

    public abstract string IconKey { get; }

    public virtual string? Subtitle => null;

    [ObservableProperty]
    private bool _isBusy;

    [ObservableProperty]
    private string? _statusMessage;

    /// <summary>Chamado sempre que a tela é exibida. Deve ser assíncrono e não bloquear o Dispatcher.</summary>
    public virtual Task OnNavigatedToAsync() => Task.CompletedTask;

    /// <summary>Executa uma ação marcando a tela como ocupada e mostrando erros na barra de status da tela.</summary>
    protected async Task RunBusyAsync(Func<Task> action, string? busyMessage = null)
    {
        IsBusy = true;
        StatusMessage = busyMessage;
        try
        {
            await action();
            if (busyMessage is not null && StatusMessage == busyMessage) StatusMessage = null;
        }
        catch (OperationCanceledException)
        {
            StatusMessage = "Cancelado.";
        }
        catch (Exception ex)
        {
            StatusMessage = $"Erro: {ex.Message}";
        }
        finally
        {
            IsBusy = false;
        }
    }
}

/// <summary>Linha genérica com status (cards do Dashboard, resultados de validação).</summary>
public sealed record StatusLine(StatusKind Status, string Text, string? Detail = null);

/// <summary>Item com caixa de seleção.</summary>
public sealed partial class SelectableItem(string name, string? detail = null) : ObservableObject
{
    public string Name { get; } = name;

    public string? Detail { get; } = detail;

    /// <summary>Tom do selo ao lado do nome (XMLs): "Original", "Personalizado" ou "Ausente".</summary>
    public string? Badge { get; init; }

    [ObservableProperty]
    private bool _isSelected;

    [ObservableProperty]
    private bool _isEnabled = true;
}

/// <summary>Valor + rótulo para ComboBoxes de enum.</summary>
public sealed record Choice<T>(T Value, string Label);
