namespace UsmtGui.Domain.Users;

/// <summary>Perfil encontrado em HKLM\...\ProfileList.</summary>
public sealed record UserProfile(
    string Sid,
    string? AccountName,
    string ProfilePath,
    DateTimeOffset? LastUse,
    bool IsLocalAccount)
{
    /// <summary>Contas de sistema (S-1-5-18/19/20) não entram na migração.</summary>
    public bool IsSystemAccount => Sid is "S-1-5-18" or "S-1-5-19" or "S-1-5-20";

    public bool IsResolved => !string.IsNullOrWhiteSpace(AccountName);

    public string DisplayName => AccountName ?? Path.GetFileName(ProfilePath);
}
