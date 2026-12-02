using UsmtGui.Application.Abstractions;
using UsmtGui.Application.Workspace;

namespace UsmtGui.Infrastructure.Persistence;

public sealed class WorkspaceCatalog(IUsmtEnvironment environment) : IWorkspaceCatalog
{
    private static readonly EnumerationOptions Recursive = new() { IgnoreInaccessible = true, RecurseSubdirectories = true };
    private static readonly EnumerationOptions TopLevel = new() { IgnoreInaccessible = true, RecurseSubdirectories = false };
    private static readonly string[] LogExtensions = [".log", ".txt", ".xml"];

    public Task<IReadOnlyList<StoreInfo>> GetStoresAsync(CancellationToken cancellationToken = default) =>
        // Somar o tamanho do store percorre muitos arquivos: fora da thread da UI.
        Task.Run<IReadOnlyList<StoreInfo>>(() =>
        {
            var root = new DirectoryInfo(environment.Paths.StoreRootDirectory);
            if (!root.Exists) return [];

            var stores = new List<StoreInfo>();
            foreach (var dir in root.EnumerateDirectories("*", TopLevel))
            {
                cancellationToken.ThrowIfCancellationRequested();
                long size = 0;
                var lastWrite = dir.LastWriteTime;
                foreach (var file in dir.EnumerateFiles("*", Recursive))
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    size += file.Length;
                    if (file.LastWriteTime > lastWrite) lastWrite = file.LastWriteTime;
                }

                // Store compactado: USMT\USMT.MIG. Sem compactação/hardlink: USMT\File.
                var usmt = Path.Combine(dir.FullName, "USMT");
                var hasData = File.Exists(Path.Combine(usmt, "USMT.MIG")) || Directory.Exists(Path.Combine(usmt, "File"));
                stores.Add(new StoreInfo(dir.Name, dir.FullName, size, lastWrite, hasData));
            }

            return stores.OrderByDescending(s => s.LastModified).ToList();
        }, cancellationToken);

    public Task<IReadOnlyList<LogFileInfo>> GetLogsAsync(CancellationToken cancellationToken = default) =>
        Task.Run<IReadOnlyList<LogFileInfo>>(() =>
        {
            var root = new DirectoryInfo(environment.Paths.LogsDirectory);
            if (!root.Exists) return [];

            return root.EnumerateFiles("*", Recursive)
                .Where(f => LogExtensions.Contains(f.Extension, StringComparer.OrdinalIgnoreCase))
                .Select(f => new LogFileInfo(
                    f.Name,
                    Path.GetRelativePath(root.FullName, f.FullName),
                    f.FullName,
                    f.Length,
                    f.LastWriteTime))
                .OrderByDescending(f => f.LastModified)
                .ToList();
        }, cancellationToken);

    public Task<IReadOnlyList<XmlFileInfo>> GetXmlFilesAsync(CancellationToken cancellationToken = default) =>
        Task.Run<IReadOnlyList<XmlFileInfo>>(() =>
        {
            // XMLs personalizados (shared\xml) primeiro; um nome repetido na pasta dos binários é ignorado,
            // igual à ordem usada por UsmtPaths.ResolveXml.
            var files = new List<XmlFileInfo>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var directory in environment.Paths.XmlSearchDirectories)
            {
                var root = new DirectoryInfo(directory);
                if (!root.Exists) continue;

                foreach (var file in root.EnumerateFiles("*.xml", TopLevel))
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    if (XmlFileClassifier.Classify(file.Name) is { } kind && seen.Add(file.Name))
                    {
                        files.Add(new XmlFileInfo(file.Name, file.FullName, file.Length, file.LastWriteTime, kind));
                    }
                }
            }

            return files.OrderBy(f => f.Kind).ThenBy(f => f.Name, StringComparer.OrdinalIgnoreCase).ToList();
        }, cancellationToken);

    public DriveSpaceInfo? GetWorkspaceDrive()
    {
        var root = Path.GetPathRoot(environment.Paths.BaseDirectory);
        if (string.IsNullOrEmpty(root)) return null;

        try
        {
            var drive = new DriveInfo(root);
            if (!drive.IsReady) return null;
            return new DriveSpaceInfo(drive.Name, string.IsNullOrWhiteSpace(drive.VolumeLabel) ? null : drive.VolumeLabel, drive.TotalSize, drive.AvailableFreeSpace);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
        {
            return null;
        }
    }
}
