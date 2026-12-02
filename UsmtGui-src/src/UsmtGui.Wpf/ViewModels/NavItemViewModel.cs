using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;

namespace UsmtGui.Wpf.ViewModels;

/// <summary>Item do menu lateral em árvore.</summary>
public sealed partial class NavItemViewModel(string title, string iconKey, Type? pageType, int depth = 0) : ObservableObject
{
    public string Title { get; } = title;

    public string IconKey { get; } = iconKey;

    public Type? PageType { get; } = pageType;

    public int Depth { get; } = depth;

    public ObservableCollection<NavItemViewModel> Children { get; } = [];

    public bool HasChildren => Children.Count > 0;

    [ObservableProperty]
    private bool _isExpanded = true;

    [ObservableProperty]
    private bool _isSelected;

    public NavItemViewModel Add(string title, string iconKey, Type pageType)
    {
        Children.Add(new NavItemViewModel(title, iconKey, pageType, Depth + 1));
        OnPropertyChanged(nameof(HasChildren));
        return this;
    }

    public IEnumerable<NavItemViewModel> SelfAndDescendants() => Children.SelectMany(c => c.SelfAndDescendants()).Prepend(this);
}
