namespace UsmtGui.Application.Abstractions;

/// <summary>Acesso mínimo a arquivos, para manter os serviços testáveis.</summary>
public interface IFileSystem
{
    bool FileExists(string path);

    /// <summary>Arquivos da pasta (sem subpastas). Pasta inexistente devolve lista vazia.</summary>
    IReadOnlyList<string> GetFiles(string directory, string searchPattern);

    void CreateDirectory(string path);

    void CopyFile(string source, string destination, bool overwrite);

    Task WriteAllTextAsync(string path, string content, CancellationToken cancellationToken = default);

    Task<string> ReadAllTextAsync(string path, CancellationToken cancellationToken = default);

    /// <summary>
    /// Lê as linhas completas de um arquivo que outro processo ainda está escrevendo
    /// (compartilhamento de leitura/escrita). Arquivo inexistente devolve lista vazia.
    /// </summary>
    /// <summary>Lê os bytes a partir de <paramref name="offset"/> de um arquivo em uso por outro processo (até <paramref name="maxBytes"/>).</summary>
    Task<byte[]> ReadSharedBytesAsync(string path, long offset, int maxBytes, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<string>> ReadSharedLinesAsync(string path, CancellationToken cancellationToken = default);
}
