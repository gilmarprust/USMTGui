using UsmtGui.Application.Abstractions;

namespace UsmtGui.Application.Progress;

/// <summary>Acompanha o arquivo /progress do USMT enquanto o processo roda.</summary>
public static class ProgressLogTail
{
    public static async Task FollowAsync(
        IFileSystem fileSystem,
        string path,
        IProgress<ProgressUpdate> progress,
        TimeProvider timeProvider,
        TimeSpan interval,
        CancellationToken cancellationToken)
    {
        var read = 0;
        while (true)
        {
            var stop = cancellationToken.IsCancellationRequested;
            read = await ReadNewAsync(fileSystem, path, progress, read).ConfigureAwait(false);
            if (stop) return;

            try
            {
                await Task.Delay(interval, timeProvider, cancellationToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                // Uma última leitura depois que o processo terminou (pega o 100% e o resultado).
            }
        }
    }

    private static async Task<int> ReadNewAsync(IFileSystem fileSystem, string path, IProgress<ProgressUpdate> progress, int alreadyRead)
    {
        var lines = await fileSystem.ReadSharedLinesAsync(path, CancellationToken.None).ConfigureAwait(false);
        for (var i = alreadyRead; i < lines.Count; i++)
        {
            if (ProgressLogParser.Parse(lines[i]) is { } update) progress.Report(update);
        }

        return Math.Max(alreadyRead, lines.Count);
    }
}
