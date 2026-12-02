using UsmtGui.Application.Workspace;

namespace UsmtGui.Application.Abstractions;

/// <summary>Leitura do conteúdo da pasta portable (stores, logs, XMLs e espaço no disco).</summary>
public interface IWorkspaceCatalog
{
    Task<IReadOnlyList<StoreInfo>> GetStoresAsync(CancellationToken cancellationToken = default);

    Task<IReadOnlyList<LogFileInfo>> GetLogsAsync(CancellationToken cancellationToken = default);

    Task<IReadOnlyList<XmlFileInfo>> GetXmlFilesAsync(CancellationToken cancellationToken = default);

    /// <summary>Unidade onde está a pasta da aplicação (normalmente o HD externo).</summary>
    DriveSpaceInfo? GetWorkspaceDrive();
}
