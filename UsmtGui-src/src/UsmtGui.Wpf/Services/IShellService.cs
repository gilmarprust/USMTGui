using System.Diagnostics;
using System.IO;

namespace UsmtGui.Wpf.Services;

/// <summary>Abre pastas e arquivos com os programas do Windows.</summary>
public interface IShellService
{
    void OpenFolder(string path);

    void OpenFile(string path);

    /// <summary>Abre um arquivo com um programa específico (ex.: CMTrace.exe para logs).</summary>
    void OpenWith(string program, string path);
}

public sealed class ShellService : IShellService
{
    public void OpenFolder(string path)
    {
        Directory.CreateDirectory(path);
        Start(new ProcessStartInfo("explorer.exe", $"\"{path}\"") { UseShellExecute = true });
    }

    public void OpenFile(string path)
    {
        if (!File.Exists(path)) return;
        Start(new ProcessStartInfo(path) { UseShellExecute = true });
    }

    public void OpenWith(string program, string path) =>
        Start(new ProcessStartInfo(program, $"\"{path}\"") { UseShellExecute = true });

    private static void Start(ProcessStartInfo info)
    {
        using var _ = Process.Start(info);
    }
}
