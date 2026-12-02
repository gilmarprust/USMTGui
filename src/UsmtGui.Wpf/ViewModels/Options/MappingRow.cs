using CommunityToolkit.Mvvm.ComponentModel;

namespace UsmtGui.Wpf.ViewModels.Options;

/// <summary>Linha editável de /mu ou /md.</summary>
public sealed partial class MappingRow : ObservableObject
{
    [ObservableProperty] private string _source = string.Empty;
    [ObservableProperty] private string _target = string.Empty;
}
