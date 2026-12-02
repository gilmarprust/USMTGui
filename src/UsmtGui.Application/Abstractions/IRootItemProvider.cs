using UsmtGui.Domain.Migration;

namespace UsmtGui.Application.Abstractions;

public interface IRootItemProvider
{
    /// <summary>Lista arquivos e pastas da raiz da unidade do sistema.</summary>
    Task<IReadOnlyList<RootItem>> GetRootItemsAsync(CancellationToken cancellationToken = default);
}
