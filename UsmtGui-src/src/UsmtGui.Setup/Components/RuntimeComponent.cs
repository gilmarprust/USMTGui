using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace UsmtGui.Setup.Components;

/// <summary>
/// .NET Desktop Runtime na pasta runtime\ (layout do zip oficial: host\fxr, shared\Microsoft.NETCore.App,
/// shared\Microsoft.WindowsDesktop.App). O UsmtGui.exe procura primeiro ali e depois num .NET instalado no Windows.
/// </summary>
public sealed class RuntimeComponent
{
    private readonly SetupContext _context;

    public RuntimeComponent(SetupContext context) => _context = context;

    public string RuntimeDirectory => Path.Combine(_context.BaseDirectory, "runtime");

    public ComponentStatus GetStatus()
    {
        var major = _context.Settings.DotnetMajor;
        var local = FindDesktopRuntime(RuntimeDirectory, major, requireHost: true);
        if (local != null) return ComponentStatus.Ok($"{local} na pasta runtime\\");

        return ComponentStatus.Missing($".NET {_context.Settings.DotnetVersion} Desktop Runtime (binários) não está na pasta runtime\\");
    }

    public bool IsInPortableFolder => FindDesktopRuntime(RuntimeDirectory, _context.Settings.DotnetMajor, requireHost: true) != null;

    /// <summary>
    /// Baixa os zips de binários x64 (não o instalador) e extrai tudo em runtime\:
    /// 1) .NET Runtime (dotnet.exe, host\fxr, shared\Microsoft.NETCore.App);
    /// 2) Windows Desktop Runtime (shared\Microsoft.WindowsDesktop.App). O zip do Desktop não traz o .NET base,
    ///    por isso os dois são necessários.
    /// O SHA-512 vem do releases.json oficial; se ele não puder ser lido, confere a assinatura da Microsoft nas DLLs.
    /// </summary>
    public async Task InstallAsync(ISetupReporter reporter, CancellationToken ct)
    {
        var settings = _context.Settings;
        var hashes = await TryGetPublishedHashesAsync(reporter, ct).ConfigureAwait(false);

        await InstallZipAsync(".NET Runtime", settings.CoreZipUrl, settings.CoreZipFileName, "hostfxr.dll", hashes, reporter, ct).ConfigureAwait(false);
        await InstallZipAsync(".NET Desktop Runtime", settings.RuntimeZipUrl, settings.RuntimeZipFileName, "PresentationFramework.dll", hashes, reporter, ct).ConfigureAwait(false);

        if (FindDesktopRuntime(RuntimeDirectory, settings.DotnetMajor, requireHost: true) == null)
            throw new InvalidOperationException("A extração terminou, mas o runtime não foi encontrado em runtime\\. Confira o log.");

        reporter.Log($".NET {settings.DotnetVersion} (Runtime + Desktop Runtime) pronto em runtime\\.");
    }

    private async Task InstallZipAsync(string label, string url, string fileName, string signedFile,
        Dictionary<string, string> hashes, ISetupReporter reporter, CancellationToken ct)
    {
        var version = _context.Settings.DotnetVersion;
        reporter.Log($"Baixando os binários do {label} {version} (x64): {url}");
        var zip = Path.Combine(_context.TempDirectory, fileName);
        await Downloader.DownloadFileAsync(url, zip, $"{label} {version}", reporter, ct).ConfigureAwait(false);

        hashes.TryGetValue(fileName, out var expectedHash);
        if (expectedHash != null)
        {
            reporter.Progress(null, $"Conferindo o SHA-512 de {fileName}…");
            if (!string.Equals(Downloader.Sha512(zip), expectedHash, StringComparison.OrdinalIgnoreCase))
            {
                File.Delete(zip);
                throw new InvalidOperationException($"O SHA-512 de {fileName} não confere com o publicado pela Microsoft. O arquivo foi descartado.");
            }
            reporter.Log($"{fileName}: SHA-512 conferido com o releases.json da Microsoft.");
        }

        reporter.Progress(null, $"Extraindo {fileName} para {RuntimeDirectory}…");
        var staging = Path.Combine(_context.TempDirectory, Path.GetFileNameWithoutExtension(fileName));
        if (Directory.Exists(staging)) Directory.Delete(staging, recursive: true);
        ZipFile.ExtractToDirectory(zip, staging);

        if (expectedHash == null)
        {
            var dll = Directory.GetFiles(staging, signedFile, SearchOption.AllDirectories).FirstOrDefault()
                ?? throw new InvalidOperationException($"{fileName} não tem o {signedFile}. Não é o zip de binários do {label}.");
            if (!Authenticode.IsMicrosoftSigned(dll, out var detail))
            {
                Directory.Delete(staging, recursive: true);
                File.Delete(zip);
                throw new InvalidOperationException($"O {signedFile} de {fileName} não passou na verificação: {detail}.");
            }
            reporter.Log($"{signedFile} {detail}.");
        }

        // Conteúdo inteiro do zip direto em runtime\.
        var count = FileOps.CopyDirectory(staging, RuntimeDirectory, reporter, ct);
        Directory.Delete(staging, recursive: true);
        File.Delete(zip);
        reporter.Log($"{fileName}: {count} arquivos extraídos em runtime\\.");
    }

    /// <summary>SHA-512 de cada zip (por nome de arquivo) no releases.json oficial; vazio se não der para ler.</summary>
    private async Task<Dictionary<string, string>> TryGetPublishedHashesAsync(ISetupReporter reporter, CancellationToken ct)
    {
        var settings = _context.Settings;
        var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        try
        {
            reporter.Progress(null, "Lendo o SHA-512 publicado pela Microsoft…");
            var json = await Downloader.GetStringAsync(settings.DotnetReleasesUrl, ct).ConfigureAwait(false);

            ReleasesIndex index;
            using (var stream = new MemoryStream(Encoding.UTF8.GetBytes(json)))
                index = (ReleasesIndex)new DataContractJsonSerializer(typeof(ReleasesIndex)).ReadObject(stream);

            var files = (index.Releases ?? new List<Release>())
                .SelectMany(r => (r.Runtime?.Files ?? new List<ReleaseFile>()).Concat(r.WindowsDesktop?.Files ?? new List<ReleaseFile>()));

            foreach (var file in files)
            {
                var name = Path.GetFileName(file.Url ?? string.Empty);
                if (!string.IsNullOrEmpty(name) && !string.IsNullOrEmpty(file.Hash) && !result.ContainsKey(name))
                    result[name] = file.Hash!;
            }

            if (!result.ContainsKey(settings.RuntimeZipFileName))
                reporter.Log($"A versão {settings.DotnetVersion} não está no releases.json; a assinatura das DLLs será conferida.");
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            reporter.Log($"Não foi possível ler o releases.json ({ex.Message}); a assinatura das DLLs será conferida.");
        }

        return result;
    }

    /// <summary>Versão do Microsoft.WindowsDesktop.App (com o NETCore.App correspondente) dentro de uma raiz do .NET.</summary>
    internal static string? FindDesktopRuntime(string root, int major, bool requireHost)
    {
        if (requireHost)
        {
            var fxr = Path.Combine(root, "host", "fxr");
            if (!Directory.Exists(fxr) || !Directory.GetFiles(fxr, "hostfxr.dll", SearchOption.AllDirectories).Any())
                return null;
        }

        var desktop = HighestVersion(Path.Combine(root, "shared", "Microsoft.WindowsDesktop.App"), major);
        var core = HighestVersion(Path.Combine(root, "shared", "Microsoft.NETCore.App"), major);
        return desktop != null && core != null ? $".NET {desktop}" : null;
    }

    private static string? HighestVersion(string directory, int major)
    {
        if (!Directory.Exists(directory)) return null;

        return Directory.GetDirectories(directory)
            .Select(Path.GetFileName)
            .Where(n => n.StartsWith(major + ".", StringComparison.Ordinal))
            .Select(n => new { Name = n, Version = ParseVersion(n) })
            .Where(v => v.Version != null)
            .OrderByDescending(v => v.Version)
            .Select(v => v.Name)
            .FirstOrDefault();
    }

    private static Version? ParseVersion(string name)
    {
        var dash = name.IndexOf('-');
        return Version.TryParse(dash > 0 ? name.Substring(0, dash) : name, out var v) ? v : null;
    }

    [DataContract]
    private sealed class ReleasesIndex
    {
        [DataMember(Name = "releases")] public List<Release>? Releases { get; set; }
    }

    [DataContract]
    private sealed class Release
    {
        [DataMember(Name = "release-version")] public string? ReleaseVersion { get; set; }

        [DataMember(Name = "runtime")] public Product? Runtime { get; set; }

        [DataMember(Name = "windowsdesktop")] public Product? WindowsDesktop { get; set; }
    }

    [DataContract]
    private sealed class Product
    {
        [DataMember(Name = "version")] public string? Version { get; set; }

        [DataMember(Name = "files")] public List<ReleaseFile>? Files { get; set; }
    }

    [DataContract]
    private sealed class ReleaseFile
    {
        [DataMember(Name = "name")] public string? Name { get; set; }

        [DataMember(Name = "rid")] public string? Rid { get; set; }

        [DataMember(Name = "url")] public string? Url { get; set; }

        [DataMember(Name = "hash")] public string? Hash { get; set; }
    }
}
