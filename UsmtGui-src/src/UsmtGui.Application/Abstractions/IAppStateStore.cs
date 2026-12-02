using UsmtGui.Application.Workspace;

namespace UsmtGui.Application.Abstractions;

/// <summary>Estado da aplicação entre execuções (preset ativo e últimas execuções).</summary>
public interface IAppStateStore
{
    Task<AppState> LoadAsync(CancellationToken cancellationToken = default);

    Task SaveAsync(AppState state, CancellationToken cancellationToken = default);
}
