using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace UsmtGui.Wpf.Views.Pages;

public partial class ConfigXmlView
{
    public ConfigXmlView() => InitializeComponent();

    /// <summary>As árvores ficam dentro de um ScrollViewer comum: repassa a roda do mouse para ele.</summary>
    private void OnTreeMouseWheel(object sender, MouseWheelEventArgs e)
    {
        if (e.Handled) return;
        e.Handled = true;

        DependencyObject? parent = (DependencyObject)sender;
        do
        {
            parent = VisualTreeHelper.GetParent(parent);
        }
        while (parent is not null and not ScrollViewer { Name: "Outer" });

        if (parent is ScrollViewer outer) outer.ScrollToVerticalOffset(outer.VerticalOffset - e.Delta / 3.0);
    }
}
