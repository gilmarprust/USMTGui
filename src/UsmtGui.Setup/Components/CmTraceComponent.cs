using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace UsmtGui.Setup.Components;

/// <summary>
/// CMTrace.exe em shared\ (opcional: o UsmtGui tem log embutido e só usa o CMTrace no botão "Abrir no CMTrace").
/// A Microsoft não publica o CMTrace avulso: ele vem no Configuration Manager (cliente em C:\Windows\CCM
/// ou na mídia em SMSSETUP\TOOLS). O assistente copia de lá ou de uma URL interna configurada no setup.ini.
/// </summary>
public sealed class CmTraceComponent
{
    private readonly SetupContext _context;

    public CmTraceComponent(SetupContext context) => _context = context;

    public string TargetPath => Path.Combine(_context.SharedDirectory, "CMTrace.exe");

    public ComponentStatus GetStatus() => File.Exists(TargetPath)
        ? ComponentStatus.Ok("CMTrace.exe em shared\\")
        : ComponentStatus.Warning("Opcional: CMTrace.exe não está em shared\\ (o log embutido continua funcionando)");

    /// <summary>CMTrace de um cliente do Configuration Manager instalado neste PC.</summary>
    public string? FindOnThisPc()
    {
        var windows = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
        foreach (var candidate in new[] { Path.Combine(windows, @"CCM\CMTrace.exe"), Path.Combine(windows, "CMTrace.exe") })
        {
            if (File.Exists(candidate)) return candidate;
        }

        return null;
    }

    public bool CanDownload => !string.IsNullOrWhiteSpace(_context.Settings.CmTraceUrl);

    public Task CopyFromAsync(string file, ISetupReporter reporter) => Task.Run(() =>
    {
        if (!Authenticode.IsMicrosoftSigned(file, out var detail))
            throw new InvalidOperationException($"{file} não passou na verificação: {detail}.");

        Directory.CreateDirectory(_context.SharedDirectory);
        if (File.Exists(TargetPath)) File.SetAttributes(TargetPath, FileAttributes.Normal);
        File.Copy(file, TargetPath, overwrite: true);
        reporter.Log($"CMTrace.exe copiado de {file} ({detail}).");
    });

    public async Task DownloadAsync(ISetupReporter reporter, CancellationToken ct)
    {
        var temp = Path.Combine(_context.TempDirectory, "CMTrace.exe");
        reporter.Log($"Baixando CMTrace.exe de {_context.Settings.CmTraceUrl}");
        await Downloader.DownloadFileAsync(_context.Settings.CmTraceUrl!, temp, "CMTrace.exe", reporter, ct).ConfigureAwait(false);
        await CopyFromAsync(temp, reporter).ConfigureAwait(false);
        File.Delete(temp);
    }
}
