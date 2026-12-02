using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Win32;

namespace UsmtGui.Setup.Components;

/// <summary>
/// Binários do USMT em shared\&lt;arquitetura&gt;. O USMT só é distribuído dentro do Windows ADK, então há três origens:
/// 1) um ADK já instalado neste PC (só copia);
/// 2) o adksetup.exe oficial, instalando apenas o recurso "User State Migration Tool" e removendo o ADK depois;
/// 3) uma pasta escolhida pelo técnico (ex.: copiada de outro PC ou de um pendrive).
/// </summary>
public sealed class UsmtComponent
{
    private const string UsmtRelative = @"Assessment and Deployment Kit\User State Migration Tool";

    private readonly SetupContext _context;

    public UsmtComponent(SetupContext context) => _context = context;

    public string TargetDirectory => Path.Combine(_context.SharedDirectory, _context.Architecture);

    public ComponentStatus GetStatus()
    {
        var scan = Path.Combine(TargetDirectory, "scanstate.exe");
        var load = Path.Combine(TargetDirectory, "loadstate.exe");
        if (File.Exists(scan) && File.Exists(load))
            return ComponentStatus.Ok($"USMT {FileVersion(scan)} em shared\\{_context.Architecture}");

        return ComponentStatus.Missing($"scanstate.exe e loadstate.exe não encontrados em shared\\{_context.Architecture}");
    }

    /// <summary>Pasta do USMT de um ADK já instalado (nulo se não houver).</summary>
    public string? FindInstalledAdk()
    {
        foreach (var root in KitsRoots())
        {
            var candidate = Path.Combine(Path.Combine(root, UsmtRelative), _context.Architecture);
            if (File.Exists(Path.Combine(candidate, "scanstate.exe"))) return candidate;
        }

        return null;
    }

    /// <summary>Aceita a própria pasta amd64 ou uma pasta acima dela (ex.: "User State Migration Tool").</summary>
    public string? ResolveSourceFolder(string folder)
    {
        if (File.Exists(Path.Combine(folder, "scanstate.exe"))) return folder;

        var sub = Path.Combine(folder, _context.Architecture);
        if (File.Exists(Path.Combine(sub, "scanstate.exe"))) return sub;

        var deep = Path.Combine(Path.Combine(folder, "User State Migration Tool"), _context.Architecture);
        return File.Exists(Path.Combine(deep, "scanstate.exe")) ? deep : null;
    }

    public Task CopyFromAsync(string sourceFolder, ISetupReporter reporter, CancellationToken ct) => Task.Run(() =>
    {
        var source = ResolveSourceFolder(sourceFolder)
            ?? throw new InvalidOperationException($"scanstate.exe não encontrado em {sourceFolder} nem na subpasta {_context.Architecture}.");

        var scan = Path.Combine(source, "scanstate.exe");
        if (!Authenticode.IsMicrosoftSigned(scan, out var detail))
            throw new InvalidOperationException($"O scanstate.exe de {source} não passou na verificação: {detail}.");

        reporter.Log($"Copiando USMT de {source} para {TargetDirectory}");
        var count = FileOps.CopyDirectory(source, TargetDirectory, reporter, ct);
        reporter.Log($"{count} arquivos copiados. USMT {FileVersion(Path.Combine(TargetDirectory, "scanstate.exe"))} ({detail}).");
    }, ct);

    /// <summary>
    /// Baixa o adksetup.exe, instala só o USMT numa pasta temporária, copia para shared\ e, se pedido, desinstala o ADK.
    /// Se o ADK já estiver instalado, apenas copia (e não desinstala nada).
    /// </summary>
    public async Task InstallFromAdkAsync(bool removeAdkAfter, ISetupReporter reporter, CancellationToken ct)
    {
        var installed = FindInstalledAdk();
        if (installed != null)
        {
            reporter.Log($"ADK já instalado neste PC: {installed}");
            await CopyFromAsync(installed, reporter, ct).ConfigureAwait(false);
            return;
        }

        var work = Path.Combine(_context.TempDirectory, "adk");
        Directory.CreateDirectory(work);
        var setup = Path.Combine(work, "adksetup.exe");

        reporter.Log($"Baixando o instalador do Windows ADK: {_context.Settings.AdkSetupUrl}");
        await Downloader.DownloadFileAsync(_context.Settings.AdkSetupUrl, setup, "adksetup.exe", reporter, ct).ConfigureAwait(false);

        if (!Authenticode.IsMicrosoftSigned(setup, out var detail))
        {
            File.Delete(setup);
            throw new InvalidOperationException($"O adksetup.exe baixado não passou na verificação: {detail}. Nada foi executado.");
        }
        reporter.Log($"adksetup.exe {FileVersion(setup)} ({detail}).");

        var installPath = Path.Combine(work, "Kits");
        var log = Path.Combine(work, "adksetup-install.log");
        reporter.Progress(null, "Instalando só o User State Migration Tool do ADK (baixa ~50 MB, leva alguns minutos)…");
        reporter.Log("adksetup.exe /quiet /features OptionId.UserStateMigrationTool");

        var exit = await RunAsync(setup,
            $"/quiet /norestart /ceip off /features OptionId.UserStateMigrationTool /installpath \"{installPath}\" /log \"{log}\"",
            ct).ConfigureAwait(false);

        // 3010 = sucesso, reinicialização pendente (não é necessária para usar o USMT).
        if (exit != 0 && exit != 3010)
            throw new InvalidOperationException($"O adksetup.exe terminou com o código {exit}. Log: {log}");

        var source = FindInstalledAdk() ?? FindUnder(installPath)
            ?? throw new InvalidOperationException($"O ADK foi instalado, mas a pasta do USMT ({_context.Architecture}) não foi encontrada. Log: {log}");

        await CopyFromAsync(source, reporter, ct).ConfigureAwait(false);

        if (removeAdkAfter)
        {
            reporter.Progress(null, "Removendo o ADK do Windows (os binários já estão em shared\\)…");
            var uninstallLog = Path.Combine(work, "adksetup-uninstall.log");
            var code = await RunAsync(setup, $"/quiet /norestart /uninstall /log \"{uninstallLog}\"", CancellationToken.None).ConfigureAwait(false);
            reporter.Log(code == 0 || code == 3010
                ? "ADK removido do Windows."
                : $"Não foi possível remover o ADK (código {code}). Ele pode ser removido em Configurações > Aplicativos.");
        }

        FileOps.TryDeleteDirectory(installPath);
    }

    private string? FindUnder(string root)
    {
        if (!Directory.Exists(root)) return null;

        return Directory.GetFiles(root, "scanstate.exe", SearchOption.AllDirectories)
            .Select(Path.GetDirectoryName)
            .FirstOrDefault(d => string.Equals(Path.GetFileName(d), _context.Architecture, StringComparison.OrdinalIgnoreCase));
    }

    private static string[] KitsRoots()
    {
        var roots = new System.Collections.Generic.List<string>();
        foreach (var view in new[] { RegistryView.Registry32, RegistryView.Registry64 })
        {
            try
            {
                using var hklm = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, view);
                using var key = hklm.OpenSubKey(@"SOFTWARE\Microsoft\Windows Kits\Installed Roots");
                if (key?.GetValue("KitsRoot10") is string root && root.Length > 0) roots.Add(root);
            }
            catch (Exception)
            {
                // Registro indisponível: segue para o caminho padrão.
            }
        }

        roots.Add(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), @"Windows Kits\10"));
        return roots.Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
    }

    private static Task<int> RunAsync(string exe, string arguments, CancellationToken ct)
    {
        var tcs = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
        var process = new Process
        {
            StartInfo = new ProcessStartInfo(exe, arguments) { UseShellExecute = false, CreateNoWindow = true },
            EnableRaisingEvents = true,
        };
        process.Exited += (_, _) =>
        {
            tcs.TrySetResult(process.ExitCode);
            process.Dispose();
        };
        process.Start();

        // Cancelar não mata o instalador (deixaria o ADK pela metade); só para de esperar.
        ct.Register(() => tcs.TrySetCanceled());
        return tcs.Task;
    }

    private static string FileVersion(string path)
    {
        var info = FileVersionInfo.GetVersionInfo(path);
        return info.FileMajorPart > 0
            ? $"{info.FileMajorPart}.{info.FileMinorPart}.{info.FileBuildPart}.{info.FilePrivatePart}"
            : info.FileVersion ?? "?";
    }
}
