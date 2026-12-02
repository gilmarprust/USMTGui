using System.Text;
using UsmtGui.Application.Abstractions;

namespace UsmtGui.Application.Progress;

public enum LogLevel
{
    Info,
    Warning,
    Error,
}

/// <summary>Linha do log do USMT (ex.: "2026-12-01 16:09:51, Warning [0x080000] ...").</summary>
public sealed record LogLine(string Text, LogLevel Level)
{
    /// <summary>"2026-12-01 16:09:51, Info" (vazio em linhas de continuação).</summary>
    public string Head { get; init; } = string.Empty;

    /// <summary>"[0x080000]" (vazio quando não houver).</summary>
    public string Code { get; init; } = string.Empty;

    public string Message { get; init; } = Text;

    /// <summary>
    /// Destaque da linha, como no CMTrace: o nível do USMT ou palavras-chave na mensagem
    /// ("error", "fail", "warning"). Os contadores usam só <see cref="Level"/>.
    /// </summary>
    public LogLevel Highlight { get; init; } = Level;

    public static LogLine Parse(string text)
    {
        // "data hora, Nível [código] mensagem".
        var comma = text.IndexOf(", ", StringComparison.Ordinal);
        var hasHead = comma is > 0 and < 40;
        var rest = hasHead ? text[(comma + 2)..] : text;

        var level = rest.StartsWith("Error", StringComparison.OrdinalIgnoreCase) || rest.StartsWith("Fatal", StringComparison.OrdinalIgnoreCase)
            ? LogLevel.Error
            : rest.StartsWith("Warning", StringComparison.OrdinalIgnoreCase)
                ? LogLevel.Warning
                : LogLevel.Info;

        var head = string.Empty;
        var code = string.Empty;
        var message = text;
        if (hasHead)
        {
            var levelEnd = rest.IndexOf(' ');
            var levelText = levelEnd < 0 ? rest : rest[..levelEnd];
            head = text[..comma] + ", " + levelText;
            var after = levelEnd < 0 ? string.Empty : rest[levelEnd..].TrimStart();
            if (after.StartsWith('[') && after.IndexOf(']') is var close and > 0)
            {
                code = after[..(close + 1)];
                after = after[(close + 1)..];
            }

            message = after.TrimEnd();
        }

        var highlight = level;
        if (level == LogLevel.Info)
        {
            if (message.Contains("error", StringComparison.OrdinalIgnoreCase) || message.Contains("fail", StringComparison.OrdinalIgnoreCase))
                highlight = LogLevel.Error;
            else if (message.Contains("warning", StringComparison.OrdinalIgnoreCase))
                highlight = LogLevel.Warning;
        }

        return new LogLine(text, level) { Head = head, Code = code, Message = message, Highlight = highlight };
    }
}

/// <summary>
/// Acompanha um arquivo de log em tempo real (como o CMTrace): lê só o que foi acrescentado,
/// em blocos, e publica linhas completas. Detecta UTF-16 pelo BOM; senão, UTF-8.
/// </summary>
public static class LogTail
{
    private const int ChunkSize = 256 * 1024;

    public static async Task FollowAsync(
        IFileSystem fileSystem,
        string path,
        IProgress<IReadOnlyList<LogLine>> lines,
        TimeProvider timeProvider,
        TimeSpan interval,
        CancellationToken cancellationToken)
    {
        long offset = 0;
        Decoder? decoder = null;
        var pending = new StringBuilder();

        while (true)
        {
            var stop = cancellationToken.IsCancellationRequested;

            // Lê tudo que estiver disponível (em blocos) antes de esperar de novo.
            while (true)
            {
                var bytes = await fileSystem.ReadSharedBytesAsync(path, offset, ChunkSize, CancellationToken.None).ConfigureAwait(false);
                if (bytes.Length == 0) break;

                var start = 0;
                if (decoder is null)
                {
                    var encoding = DetectEncoding(bytes, out start);
                    decoder = encoding.GetDecoder();
                }

                offset += bytes.Length;
                var chars = new char[decoder.GetCharCount(bytes, start, bytes.Length - start)];
                var count = decoder.GetChars(bytes, start, bytes.Length - start, chars, 0);
                pending.Append(chars, 0, count);

                var batch = TakeCompleteLines(pending);
                if (batch.Count > 0) lines.Report(batch);
                if (bytes.Length < ChunkSize) break;
            }

            if (stop)
            {
                // Sobrou uma linha sem quebra no fim: publica assim mesmo.
                if (pending.Length > 0) lines.Report([LogLine.Parse(pending.ToString().TrimEnd('\r'))]);
                return;
            }

            try
            {
                await Task.Delay(interval, timeProvider, cancellationToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
            }
        }
    }

    private static Encoding DetectEncoding(byte[] bytes, out int bomLength)
    {
        if (bytes.Length >= 2 && bytes[0] == 0xFF && bytes[1] == 0xFE)
        {
            bomLength = 2;
            return Encoding.Unicode;
        }

        if (bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF)
        {
            bomLength = 3;
            return Encoding.UTF8;
        }

        bomLength = 0;
        return Encoding.UTF8;
    }

    private static List<LogLine> TakeCompleteLines(StringBuilder pending)
    {
        var text = pending.ToString();
        var end = text.LastIndexOf('\n');
        if (end < 0) return [];

        pending.Clear().Append(text, end + 1, text.Length - end - 1);
        return text[..end]
            .Split('\n')
            .Select(l => l.TrimEnd('\r'))
            .Where(l => l.Length > 0)
            .Select(LogLine.Parse)
            .ToList();
    }
}
