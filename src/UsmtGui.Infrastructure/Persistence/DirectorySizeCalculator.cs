using UsmtGui.Application.Abstractions;

namespace UsmtGui.Infrastructure.Persistence;

public sealed class DirectorySizeCalculator : IDirectorySizeCalculator
{
    public Task<long> GetSizeAsync(string path, CancellationToken cancellationToken = default) =>
        Task.Run(() =>
        {
            if (!Directory.Exists(path)) return 0L;

            var options = new EnumerationOptions
            {
                IgnoreInaccessible = true,
                RecurseSubdirectories = true,
                AttributesToSkip = FileAttributes.ReparsePoint,
            };

            long total = 0;
            foreach (var file in new DirectoryInfo(path).EnumerateFiles("*", options))
            {
                cancellationToken.ThrowIfCancellationRequested();
                try
                {
                    total += file.Length;
                }
                catch (IOException)
                {
                    // Arquivo removido durante a contagem.
                }
            }

            return total;
        }, cancellationToken);
}
