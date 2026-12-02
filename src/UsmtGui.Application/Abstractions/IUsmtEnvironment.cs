namespace UsmtGui.Application.Abstractions;

public interface IUsmtEnvironment
{
    UsmtPaths Paths { get; }

    /// <summary>amd64, x86 ou arm64, conforme o sistema operacional.</summary>
    string Architecture { get; }

    bool IsElevated { get; }

    bool BinariesFound { get; }

    string ComputerName { get; }

    /// <summary>DOMINIO\Usuario de quem está executando a aplicação.</summary>
    string CurrentUser { get; }

    /// <summary>FileVersion do scanstate.exe encontrado (nulo se não encontrado).</summary>
    string? UsmtVersion { get; }
}
