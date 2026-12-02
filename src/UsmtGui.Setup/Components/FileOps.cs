using System.IO;
using System.Threading;

namespace UsmtGui.Setup.Components;

internal static class FileOps
{
    /// <summary>Copia uma pasta inteira, sobrescrevendo arquivos que já existem.</summary>
    public static int CopyDirectory(string source, string destination, ISetupReporter? reporter, CancellationToken ct)
    {
        var count = 0;
        Directory.CreateDirectory(destination);

        foreach (var dir in Directory.GetDirectories(source, "*", SearchOption.AllDirectories))
            Directory.CreateDirectory(Path.Combine(destination, dir.Substring(source.Length).TrimStart('\\', '/')));

        var files = Directory.GetFiles(source, "*", SearchOption.AllDirectories);
        foreach (var file in files)
        {
            ct.ThrowIfCancellationRequested();
            var target = Path.Combine(destination, file.Substring(source.Length).TrimStart('\\', '/'));
            if (File.Exists(target)) File.SetAttributes(target, FileAttributes.Normal);
            File.Copy(file, target, overwrite: true);
            count++;
            reporter?.Progress(count * 100 / files.Length, $"Copiando {count} de {files.Length} arquivos…");
        }

        return count;
    }

    public static void TryDeleteDirectory(string path)
    {
        try
        {
            if (Directory.Exists(path)) Directory.Delete(path, recursive: true);
        }
        catch (IOException)
        {
        }
        catch (System.UnauthorizedAccessException)
        {
        }
    }
}
