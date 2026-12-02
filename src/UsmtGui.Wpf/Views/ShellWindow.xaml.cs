using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using UsmtGui.Wpf.Services;
using UsmtGui.Wpf.ViewModels;
using UsmtGui.Wpf.ViewModels.Pages;

namespace UsmtGui.Wpf.Views;

public partial class ShellWindow
{
    private const int DwmUseImmersiveDarkMode = 20;
    private const int DwmBorderColor = 34;
    private const int DwmCaptionColor = 35;
    private const int SmCxFrame = 32;
    private const int SmCyFrame = 33;
    private const int SmCxPaddedBorder = 92;

    public ShellWindow(ShellViewModel viewModel, ScanStateViewModel scanState, LoadStateViewModel loadState, MigrationMonitor monitor)
    {
        InitializeComponent();
        DataContext = viewModel;
        Footer.DataContext = monitor;

        // Fechar com ScanState/LoadState em andamento: confirma e cancela o processo.
        Closing += (_, e) => e.Cancel = !scanState.ConfirmClose() || !loadState.ConfirmClose();
        SourceInitialized += (_, _) => ApplyDarkFrame();
        StateChanged += (_, _) => UpdateMaximizedState();
        DpiChanged += (_, _) => UpdateMaximizedState();
        Loaded += async (_, _) =>
        {
            UpdateMaximizedState();
            await viewModel.LoadCommand.ExecuteAsync(null);
        };
    }

    private void Minimize_OnClick(object sender, RoutedEventArgs e) => SystemCommands.MinimizeWindow(this);

    private void MaximizeRestore_OnClick(object sender, RoutedEventArgs e)
    {
        if (WindowState == WindowState.Maximized)
            SystemCommands.RestoreWindow(this);
        else
            SystemCommands.MaximizeWindow(this);
    }

    private void Close_OnClick(object sender, RoutedEventArgs e) => SystemCommands.CloseWindow(this);

    /// <summary>Clique no logo abre o menu do sistema, como o ícone da barra de título padrão.</summary>
    private void BrandLogo_OnClick(object sender, MouseButtonEventArgs e)
    {
        var element = (FrameworkElement)sender;
        SystemCommands.ShowSystemMenu(this, element.PointToScreen(new Point(0, element.ActualHeight)));
    }

    /// <summary>
    /// Maximizada, a janela sem chrome passa da tela pela espessura da borda de redimensionamento;
    /// a margem compensa isso. Também troca o glifo maximizar/restaurar.
    /// </summary>
    private void UpdateMaximizedState()
    {
        var maximized = WindowState == WindowState.Maximized;
        MaximizeButton.Content = maximized ? "" : "";
        MaximizeButton.ToolTip = maximized ? "Restaurar" : "Maximizar";

        if (!maximized)
        {
            RootGrid.Margin = new Thickness(0);
            return;
        }

        var scale = DpiScale();
        var dpi = (uint)Math.Round(96 * scale);
        var padded = GetSystemMetricsForDpi(SmCxPaddedBorder, dpi);
        var x = (GetSystemMetricsForDpi(SmCxFrame, dpi) + padded) / scale;
        var y = (GetSystemMetricsForDpi(SmCyFrame, dpi) + padded) / scale;
        RootGrid.Margin = new Thickness(x, y, x, y);
    }

    private double DpiScale()
    {
        var source = PresentationSource.FromVisual(this);
        return source?.CompositionTarget?.TransformToDevice.M11 is { } scale and > 0 ? scale : 1.0;
    }

    /// <summary>Moldura escura (borda e cantos) no Windows 10 20H1+/11; ignorado em versões sem suporte.</summary>
    private void ApplyDarkFrame()
    {
        var handle = new WindowInteropHelper(this).Handle;
        var enabled = 1;
        _ = DwmSetWindowAttribute(handle, DwmUseImmersiveDarkMode, ref enabled, sizeof(int));

        // COLORREF 0x00BBGGRR: mesma cor da barra superior (#383838) e borda discreta (#2A2A2A).
        var caption = 0x00383838;
        _ = DwmSetWindowAttribute(handle, DwmCaptionColor, ref caption, sizeof(int));
        var border = 0x002A2A2A;
        _ = DwmSetWindowAttribute(handle, DwmBorderColor, ref border, sizeof(int));
    }

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

    [DllImport("user32.dll")]
    private static extern int GetSystemMetricsForDpi(int index, uint dpi);
}
