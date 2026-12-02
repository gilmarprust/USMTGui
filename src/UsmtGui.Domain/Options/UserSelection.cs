namespace UsmtGui.Domain.Options;

public enum UserSelectionMode
{
    /// <summary>/ue:* seguido de /ui:&lt;conta&gt; para cada usuário escolhido.</summary>
    Selected,

    /// <summary>/all</summary>
    All,

    /// <summary>/uel:&lt;dias&gt; ou /uel:AAAA/MM/DD</summary>
    LastLogon,
}

/// <summary>
/// Quais perfis entram na migração. Os usuários são guardados pelo SID; a conta
/// DOMINIO\Usuario só é resolvida na montagem do comando, porque o USMT documenta
/// /ui e /ue apenas por nome.
/// </summary>
public sealed record UserSelection
{
    public UserSelectionMode Mode { get; init; } = UserSelectionMode.Selected;

    public IReadOnlyList<string> IncludedSids { get; init; } = [];

    /// <summary>
    /// Verdadeiro: passa o SID direto em /ui (padrão).
    /// Falso: converte o SID em DOMINIO\Usuario (forma documentada pela Microsoft).
    /// </summary>
    public bool UseSidInCommand { get; init; } = true;

    /// <summary>Padrões extras para /ue (ex.: *\Administrador).</summary>
    public IReadOnlyList<string> ExcludedAccounts { get; init; } = [];

    public int? LastLogonDays { get; init; }

    public DateOnly? LastLogonSince { get; init; }

    public static UserSelection AllUsers { get; } = new() { Mode = UserSelectionMode.All };
}
