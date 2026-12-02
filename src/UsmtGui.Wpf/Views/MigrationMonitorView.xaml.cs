using System.Windows;
using UsmtGui.Wpf.Services;

namespace UsmtGui.Wpf.Views;

public partial class MigrationMonitorView
{
    private MigrationMonitor? _monitor;

    public MigrationMonitorView()
    {
        InitializeComponent();
        DataContextChanged += (_, e) => Attach(e.NewValue as MigrationMonitor);
    }

    private void Attach(MigrationMonitor? monitor)
    {
        if (_monitor is not null) _monitor.LogAppended -= OnLogAppended;
        _monitor = monitor;
        if (_monitor is not null) _monitor.LogAppended += OnLogAppended;
    }

    /// <summary>"Acompanhar" ligado: rola até a última linha, como o CMTrace.</summary>
    private void OnLogAppended(object? sender, EventArgs e)
    {
        if (_monitor is not { FollowLog: true } || LogList.Items.Count == 0) return;
        LogList.ScrollIntoView(LogList.Items[^1]);
    }
}
