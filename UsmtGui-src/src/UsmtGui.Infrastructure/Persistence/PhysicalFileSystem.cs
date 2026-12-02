using System.Text;
using UsmtGui.Application.Abstractions;

namespace UsmtGui.Infrastructure.Persistence;

public sealed class PhysicalFileSystem : IFileSystem
{
    private static readonly UTF8Encoding Utf8NoBom = new(false);

    public bool FileExists(string path) => File.Exists(path);

    public IReadOnlyList<string> GetFiles(string directory, string searchPattern) =>
        Directory.Exists(directory)
            ? Directory.GetFiles(directory, searchPattern, new EnumerationOptions { IgnoreInaccessible = true })
            : [];

    public void CreateDirectory(string path) => Directory.CreateDirectory(path);

    public void CopyFile(string source, string destination, bool overwrite) => File.Copy(source, destination, overwrite);

    public Task WriteAllTextAsync(string path, string content, CancellationToken cancellationToken = default) =>
        File.WriteAllTextAsync(path, content, Utf8NoBom, cancellationToken);

    public Task<string> ReadAllTextAsync(string path, CancellationToken cancellationToken = default) =>
        File.ReadAllTextAsync(path, cancellationToken);

    public async Task<byte[]> ReadSharedBytesAsync(string path, long offset, int maxBytes, CancellationToken cancellationToken = default)
    {
        if (!File.Exists(path)) return [];

        try
        {
            await using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, 4096, useAsync: true);
            if (stream.Length <= offset) return [];

            stream.Seek(offset, SeekOrigin.Begin);
            var buffer = new byte[(int)Math.Min(maxBytes, stream.Length - offset)];
            var read = await stream.ReadAtLeastAsync(buffer, buffer.Length, throwOnEndOfStream: false, cancellationToken).ConfigureAwait(false);
            return read == buffer.Length ? buffer : buffer[..read];
        }
        catch (IOException)
        {
            return [];
        }
    }

    public async Task<IReadOnlyList<string>> ReadSharedLinesAsync(string path, CancellationToken cancellationToken = default)
    {
        if (!File.Exists(path)) return [];

        try
        {
            await using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, 4096, useAsync: true);
            using var reader = new StreamReader(stream, Encoding.UTF8, detectEncodingFromByteOrderMarks: true);
            var text = await reader.ReadToEndAsync(cancellationToken).ConfigureAwait(false);

            // A última linha só entra quando o USMT terminar de escrevê-la.
            var end = text.LastIndexOf('\n');
            if (end < 0) return [];
            return text[..end].Split('\n').Select(l => l.TrimEnd('\r')).ToList();
        }
        catch (IOException)
        {
            return [];
        }
    }
}
