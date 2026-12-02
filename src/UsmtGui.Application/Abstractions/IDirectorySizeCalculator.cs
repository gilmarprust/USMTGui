namespace UsmtGui.Application.Abstractions;

public interface IDirectorySizeCalculator
{
    /// <summary>Soma o tamanho dos arquivos da pasta (sem seguir junções). Ignora o que não puder ler.</summary>
    Task<long> GetSizeAsync(string path, CancellationToken cancellationToken = default);
}
