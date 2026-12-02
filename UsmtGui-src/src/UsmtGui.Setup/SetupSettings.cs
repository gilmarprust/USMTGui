using System;
using System.Collections.Generic;
using System.IO;

namespace UsmtGui.Setup;

/// <summary>
/// Endereços usados pelo assistente. Os valores padrão são as fontes oficiais da Microsoft.
/// Se algum link mudar, dá para sobrescrever em shared\config\setup.ini (Chave=Valor, uma por linha),
/// sem recompilar.
/// </summary>
public sealed class SetupSettings
{
    public const string FileName = "setup.ini";

    /// <summary>Versão do .NET Desktop Runtime baixada para runtime\ (a mesma usada para compilar o UsmtGui.exe).</summary>
    public string DotnetVersion { get; private set; } = "10.0.15";

    /// <summary>Canal (major.minor) da versão, ex.: 10.0.</summary>
    public string DotnetChannel
    {
        get
        {
            var parts = DotnetVersion.Split('.');
            return parts.Length >= 2 ? parts[0] + "." + parts[1] : DotnetVersion;
        }
    }

    /// <summary>
    /// Zip com os binários do Windows Desktop Runtime x64 (o mesmo arquivo do link "Binaries x64" de
    /// dotnet.microsoft.com/download/dotnet/thank-you/runtime-desktop-&lt;versão&gt;-windows-x64-binaries-zip).
    /// </summary>
    public string RuntimeZipUrl => Get("RuntimeZipUrl")
        ?? $"https://builds.dotnet.microsoft.com/dotnet/WindowsDesktop/{DotnetVersion}/windowsdesktop-runtime-{DotnetVersion}-win-x64.zip";

    public string RuntimeZipFileName => $"windowsdesktop-runtime-{DotnetVersion}-win-x64.zip";

    /// <summary>
    /// Zip com os binários do .NET Runtime x64 (dotnet.exe, host\fxr, Microsoft.NETCore.App). O zip do Desktop
    /// não traz o .NET base, então os dois são baixados.
    /// </summary>
    public string CoreZipUrl => Get("CoreZipUrl")
        ?? $"https://builds.dotnet.microsoft.com/dotnet/Runtime/{DotnetVersion}/dotnet-runtime-{DotnetVersion}-win-x64.zip";

    public string CoreZipFileName => $"dotnet-runtime-{DotnetVersion}-win-x64.zip";

    /// <summary>Metadados oficiais das versões do canal (traz a URL e o SHA-512 de cada arquivo).</summary>
    public string DotnetReleasesUrl => Get("DotnetReleasesUrl")
        ?? $"https://builds.dotnet.microsoft.com/dotnet/release-metadata/{DotnetChannel}/releases.json";

    /// <summary>adksetup.exe do Windows ADK mais recente (página: learn.microsoft.com/windows-hardware/get-started/adk-install).</summary>
    public string AdkSetupUrl => Get("AdkSetupUrl") ?? "https://go.microsoft.com/fwlink/?linkid=2289980";

    public string AdkPageUrl => Get("AdkPageUrl") ?? "https://learn.microsoft.com/windows-hardware/get-started/adk-install";

    public string DotnetPageUrl => Get("DotnetPageUrl")
        ?? $"https://dotnet.microsoft.com/pt-br/download/dotnet/thank-you/runtime-desktop-{DotnetVersion}-windows-x64-binaries-zip";

    /// <summary>Opcional: URL interna (da empresa) de onde baixar o CMTrace.exe. A Microsoft não publica ele avulso.</summary>
    public string? CmTraceUrl => Get("CmTraceUrl");

    public int DotnetMajor
    {
        get
        {
            var dot = DotnetChannel.IndexOf('.');
            return int.TryParse(dot > 0 ? DotnetChannel.Substring(0, dot) : DotnetChannel, out var major) ? major : 10;
        }
    }

    private readonly Dictionary<string, string> _values = new(StringComparer.OrdinalIgnoreCase);

    private string? Get(string key) =>
        _values.TryGetValue(key, out var value) && !string.IsNullOrWhiteSpace(value) ? value : null;

    public static SetupSettings Load(string path)
    {
        var settings = new SetupSettings();
        if (!File.Exists(path)) return settings;

        foreach (var raw in File.ReadAllLines(path))
        {
            var line = raw.Trim();
            if (line.Length == 0 || line.StartsWith(";") || line.StartsWith("#") || line.StartsWith("[")) continue;

            var eq = line.IndexOf('=');
            if (eq <= 0) continue;
            settings._values[line.Substring(0, eq).Trim()] = line.Substring(eq + 1).Trim();
        }

        if (settings.Get("DotnetVersion") is { } version) settings.DotnetVersion = version;
        return settings;
    }
}
