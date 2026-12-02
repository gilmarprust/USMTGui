namespace UsmtGui.Domain.Options;

/// <summary>/mu:Antigo:Novo ou /md:DominioAntigo:DominioNovo</summary>
public sealed record AccountMapping(string Source, string Target);

public sealed record LoadStateOptions
{
    public CommonOptions Common { get; init; } = new();

    /// <summary>/lac: cria contas locais inexistentes no destino.</summary>
    public bool CreateLocalAccounts { get; init; } = true;

    /// <summary>Senha opcional de /lac:senha.</summary>
    public string? LocalAccountPassword { get; init; }

    /// <summary>/lae: habilita as contas criadas por /lac.</summary>
    public bool EnableLocalAccounts { get; init; } = true;

    public IReadOnlyList<AccountMapping> MoveUsers { get; init; } = [];

    public IReadOnlyList<AccountMapping> MoveDomains { get; init; } = [];
}
