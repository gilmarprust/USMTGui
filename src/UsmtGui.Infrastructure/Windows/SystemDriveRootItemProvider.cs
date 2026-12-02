using UsmtGui.Application.Abstractions;
using UsmtGui.Domain.Migration;

namespace UsmtGui.Infrastructure.Windows;

/// <summary>Lista a raiz da unidade do sistema para o técnico escolher o que excluir.</summary>
public sealed class SystemDriveRootItemProvider(string? rootOverride = null) : IRootItemProvider
{
    /// <summary>Itens gerenciados pelo Windows; aparecem marcados e desabilitados na UI.</summary>
    public static readonly IReadOnlySet<string> WindowsManaged = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        "$Recycle.Bin", "$WinREAgent", "$Windows.~BT", "$Windows.~WS", "$SysReset", "Config.Msi",
        "Documents and Settings", "PerfLogs", "Program Files", "Program Files (x86)", "ProgramData",
        "Recovery", "System Volume Information", "Users", "Windows", "Windows.old",
        "pagefile.sys", "hiberfil.sys", "swapfile.sys", "DumpStack.log", "DumpStack.log.tmp", "bootmgr", "BOOTNXT",
    };

    public Task<IReadOnlyList<RootItem>> GetRootItemsAsync(CancellationToken cancellationToken = default) =>
        Task.Run<IReadOnlyList<RootItem>>(() => Enumerate(cancellationToken), cancellationToken);

    private List<RootItem> Enumerate(CancellationToken cancellationToken)
    {
        var root = rootOverride ?? Path.GetPathRoot(System.Environment.SystemDirectory) ?? @"C:\";
        var options = new EnumerationOptions { IgnoreInaccessible = true, AttributesToSkip = 0, RecurseSubdirectories = false };
        var items = new List<RootItem>();

        foreach (var entry in new DirectoryInfo(root).EnumerateFileSystemInfos("*", options))
        {
            cancellationToken.ThrowIfCancellationRequested();
            var isDirectory = entry.Attributes.HasFlag(FileAttributes.Directory);

            // Junções (ex.: "Documents and Settings") não são migradas pelo USMT.
            if (isDirectory && entry.Attributes.HasFlag(FileAttributes.ReparsePoint)) continue;

            items.Add(new RootItem(
                Name: entry.Name,
                FullPath: entry.FullName,
                IsDirectory: isDirectory,
                IsHiddenOrSystem: entry.Attributes.HasFlag(FileAttributes.Hidden) || entry.Attributes.HasFlag(FileAttributes.System),
                IsWindowsManaged: WindowsManaged.Contains(entry.Name)));
        }

        return items
            .OrderByDescending(i => i.IsDirectory)
            .ThenBy(i => i.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }
}
