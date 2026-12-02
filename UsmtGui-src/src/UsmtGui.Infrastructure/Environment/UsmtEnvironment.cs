using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Text.Json;
using UsmtGui.Application.Abstractions;

namespace UsmtGui.Infrastructure.Environment;

public sealed class UsmtEnvironment : IUsmtEnvironment
{
    public UsmtEnvironment(string baseDirectory, AppSettings settings)
    {
        Architecture = RuntimeInformation.OSArchitecture switch
        {
            System.Runtime.InteropServices.Architecture.X86 => "x86",
            System.Runtime.InteropServices.Architecture.Arm64 => "arm64",
            _ => "amd64",
        };

        var binaries = string.IsNullOrWhiteSpace(settings.BinariesDirectory)
            ? DetectBinaries(baseDirectory, Architecture)
            : Full(baseDirectory, settings.BinariesDirectory);

        // Estrutura do HD externo: shared\amd64 (binários do ADK), shared\xml (XMLs personalizados),
        // shared\config (presets e estado). Layouts antigos (amd64 na raiz) continuam funcionando.
        var xml = !string.IsNullOrWhiteSpace(settings.XmlDirectory)
            ? Full(baseDirectory, settings.XmlDirectory)
            : FirstExisting(binaries, Path.Combine(baseDirectory, "shared", "xml"));
        var config = !string.IsNullOrWhiteSpace(settings.ConfigDirectory)
            ? Full(baseDirectory, settings.ConfigDirectory)
            : FirstExisting(Path.Combine(baseDirectory, "Config"), Path.Combine(baseDirectory, "shared", "config"));

        Paths = new UsmtPaths(
            BaseDirectory: baseDirectory,
            BinariesDirectory: binaries,
            XmlDirectory: xml,
            StoreRootDirectory: Full(baseDirectory, settings.StoreRootDirectory),
            LogsDirectory: Full(baseDirectory, settings.LogsDirectory),
            ConfigDirectory: config)
        {
            // Os XMLs padrão do ADK (MigApp, MigDocs, MigUser, Config_*.xml) ficam junto dos binários.
            ExtraXmlDirectories = [binaries],
        };
    }

    public UsmtPaths Paths { get; }

    public string Architecture { get; }

    public bool BinariesFound => File.Exists(Paths.ScanStateExe) && File.Exists(Paths.LoadStateExe);

    public string ComputerName => System.Environment.MachineName;

    public string CurrentUser => $"{System.Environment.UserDomainName}\\{System.Environment.UserName}";

    public string? UsmtVersion
    {
        get
        {
            if (!File.Exists(Paths.ScanStateExe)) return null;
            var info = System.Diagnostics.FileVersionInfo.GetVersionInfo(Paths.ScanStateExe);
            return info.FileMajorPart > 0
                ? $"{info.FileMajorPart}.{info.FileMinorPart}.{info.FileBuildPart}.{info.FilePrivatePart}"
                : info.FileVersion;
        }
    }

    public bool IsElevated
    {
        get
        {
            if (!OperatingSystem.IsWindows()) return false;
            using var identity = WindowsIdentity.GetCurrent();
            return new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator);
        }
    }

    public static AppSettings LoadSettings(string baseDirectory)
    {
        var path = Path.Combine(baseDirectory, AppSettings.FileName);
        if (!File.Exists(path)) return new AppSettings();

        return JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(path), JsonOptions.Default) ?? new AppSettings();
    }

    /// <summary>Procura scanstate.exe nos layouts comuns de extração do ADK.</summary>
    internal static string DetectBinaries(string baseDirectory, string architecture)
    {
        string[] candidates =
        [
            Path.Combine(baseDirectory, "shared", architecture),
            Path.Combine(baseDirectory, architecture),
            Path.Combine(baseDirectory, "USMT", architecture),
            Path.Combine(baseDirectory, "bin", architecture),
            baseDirectory,
        ];

        return candidates.FirstOrDefault(c => File.Exists(Path.Combine(c, "scanstate.exe"))) ?? candidates[0];
    }

    /// <summary>Primeiro candidato preferido que existir (da direita para a esquerda); senão o padrão.</summary>
    private static string FirstExisting(string fallback, string preferred) =>
        Directory.Exists(preferred) ? preferred : fallback;

    private static string Full(string baseDirectory, string path) =>
        Path.GetFullPath(Path.IsPathRooted(path) ? path : Path.Combine(baseDirectory, path));
}
