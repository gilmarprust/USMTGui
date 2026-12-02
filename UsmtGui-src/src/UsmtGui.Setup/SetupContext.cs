using System;
using System.Diagnostics;
using System.IO;
using UsmtGui.Setup.Components;

namespace UsmtGui.Setup;

/// <summary>Pastas da estrutura portable e os três componentes que o assistente gerencia.</summary>
public sealed class SetupContext
{
    public const string MainExeName = "UsmtGui.App.exe";

    public SetupContext(string baseDirectory)
    {
        // O assistente fica em runtime\UsmtGui.Setup.exe: a raiz portable é a pasta acima.
        // (Se for copiado para a raiz, também funciona.)
        var exeDirectory = Path.GetFullPath(baseDirectory).TrimEnd('\\', '/');
        BaseDirectory = string.Equals(Path.GetFileName(exeDirectory), "runtime", StringComparison.OrdinalIgnoreCase)
            ? Path.GetDirectoryName(exeDirectory)!
            : exeDirectory;
        SharedDirectory = Path.Combine(BaseDirectory, "shared");
        ConfigDirectory = Path.Combine(SharedDirectory, "config");
        TempDirectory = Path.Combine(Path.GetTempPath(), "UsmtGui.Setup");
        Architecture = DetectArchitecture();
        Settings = SetupSettings.Load(Path.Combine(ConfigDirectory, SetupSettings.FileName));

        Runtime = new RuntimeComponent(this);
        Usmt = new UsmtComponent(this);
        CmTrace = new CmTraceComponent(this);
    }

    public string BaseDirectory { get; }

    public string SharedDirectory { get; }

    public string ConfigDirectory { get; }

    public string TempDirectory { get; }

    /// <summary>amd64, x86 ou arm64: a mesma regra do UsmtGui.exe para achar shared\&lt;arquitetura&gt;.</summary>
    public string Architecture { get; }

    public SetupSettings Settings { get; }

    public RuntimeComponent Runtime { get; }

    public UsmtComponent Usmt { get; }

    public CmTraceComponent CmTrace { get; }

    /// <summary>O app WPF fica em runtime\, junto do .NET (o UsmtGui.exe da raiz é só o verificador).</summary>
    public string MainExe => Path.Combine(BaseDirectory, "runtime", MainExeName);

    public bool MainExeFound => File.Exists(MainExe);

    /// <summary>CMTrace é opcional: o UsmtGui tem visualizador de log embutido.</summary>
    /// <summary>Exige o runtime na pasta runtime\ (um .NET instalado no Windows não conta).</summary>
    public bool ReadyToLaunch => MainExeFound && Runtime.IsInPortableFolder && Usmt.GetStatus().IsOk;

    public bool TryLaunchMain(out string? error)
    {
        error = null;
        if (!MainExeFound)
        {
            error = $"{MainExeName} não encontrado em {Path.GetDirectoryName(MainExe)}.";
            return false;
        }

        try
        {
            // O assistente já roda como administrador, então o app abre sem outro prompt do UAC.
            using var _ = Process.Start(new ProcessStartInfo(MainExe)
            {
                UseShellExecute = true,
                WorkingDirectory = BaseDirectory,
            });
            return true;
        }
        catch (Exception ex)
        {
            error = ex.Message;
            return false;
        }
    }

    private static string DetectArchitecture()
    {
        // Num processo 64-bit PROCESSOR_ARCHITECTURE já é o do sistema; num 32-bit sob WOW64 vem em PROCESSOR_ARCHITEW6432.
        var arch = Environment.GetEnvironmentVariable("PROCESSOR_ARCHITEW6432")
                   ?? Environment.GetEnvironmentVariable("PROCESSOR_ARCHITECTURE")
                   ?? string.Empty;

        if (arch.Equals("ARM64", StringComparison.OrdinalIgnoreCase)) return "arm64";
        if (arch.Equals("x86", StringComparison.OrdinalIgnoreCase)) return "x86";
        return "amd64";
    }
}
