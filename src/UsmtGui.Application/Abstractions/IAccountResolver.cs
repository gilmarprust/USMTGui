namespace UsmtGui.Application.Abstractions;

public interface IAccountResolver
{
    /// <summary>Converte SID em DOMINIO\Usuario. Retorna nulo se não for possível resolver.</summary>
    string? TryResolve(string sid);
}
