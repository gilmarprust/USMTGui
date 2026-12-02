using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace UsmtGui.Launcher;

/// <summary>
/// Ponto de entrada da pasta portable. Sem janela própria:
/// - runtime do .NET e app presentes: abre runtime\UsmtGui.App.exe (repassando os argumentos);
/// - faltando algo: abre runtime\UsmtGui.Setup.exe /setup, que baixa e coloca cada item na pasta.
/// A falta do USMT (shared\amd64) é tratada pelo próprio app, que oferece abrir o assistente.
/// </summary>
internal static class Program
{
    private const int DotnetMajor = 10;
    private const string Title = "USMT Gui";

    [STAThread]
    private static int Main(string[] args)
    {
        var root = Path.GetDirectoryName(Path.GetFullPath(Application.ExecutablePath))!;
        var runtime = Path.Combine(root, "runtime");
        var app = Path.Combine(runtime, "UsmtGui.App.exe");
        var setup = Path.Combine(runtime, "UsmtGui.Setup.exe");

        if (File.Exists(app) && RuntimeFound(runtime))
            return Start(app, string.Join(" ", args.Select(Quote))) ? 0 : 1;

        if (File.Exists(setup))
            return Start(setup, "/setup") ? 0 : 1;

        MessageBox.Show(
            "Faltam arquivos na pasta do USMT Gui e o assistente não foi encontrado.\n\n" +
            $"Esperado: {setup}\n\n" +
            "Baixe a versão completa na página Releases do projeto e extraia por cima desta pasta.",
            Title, MessageBoxButtons.OK, MessageBoxIcon.Error);
        return 2;
    }

    /// <summary>
    /// Só vale o .NET Desktop Runtime da pasta runtime\ (portable). Um .NET instalado no Windows é ignorado de
    /// propósito: ele pode estar incompleto ou ser de outra versão, e aí o app mostraria o aviso do instalador do .NET.
    /// </summary>
    private static bool RuntimeFound(string runtime) => HasDesktopRuntime(runtime, requireHost: true);

    private static bool HasDesktopRuntime(string root, bool requireHost)
    {
        try
        {
            if (requireHost)
            {
                var fxr = Path.Combine(root, @"host\fxr");
                if (!Directory.Exists(fxr) || !Directory.GetFiles(fxr, "hostfxr.dll", SearchOption.AllDirectories).Any()) return false;
            }

            return HasMajor(Path.Combine(root, @"shared\Microsoft.WindowsDesktop.App")) &&
                   HasMajor(Path.Combine(root, @"shared\Microsoft.NETCore.App"));
        }
        catch (Exception)
        {
            return false;
        }
    }

    private static bool HasMajor(string folder) =>
        Directory.Exists(folder) &&
        Directory.GetDirectories(folder).Any(d => Path.GetFileName(d).StartsWith(DotnetMajor + ".", StringComparison.Ordinal));

    private static bool Start(string exe, string arguments)
    {
        try
        {
            using var _ = Process.Start(new ProcessStartInfo(exe, arguments)
            {
                UseShellExecute = true,
                WorkingDirectory = Path.GetDirectoryName(exe),
            });
            return true;
        }
        catch (Win32Exception ex) when (ex.NativeErrorCode == 1223)
        {
            // Usuário recusou o prompt do UAC.
            return false;
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Não foi possível abrir {Path.GetFileName(exe)}.\n\n{ex.Message}", Title, MessageBoxButtons.OK, MessageBoxIcon.Error);
            return false;
        }
    }

    private static string Quote(string arg) =>
        arg.Length > 0 && arg.IndexOfAny(new[] { ' ', '\t', '"' }) < 0 ? arg : "\"" + arg.Replace("\"", "\\\"") + "\"";
}
