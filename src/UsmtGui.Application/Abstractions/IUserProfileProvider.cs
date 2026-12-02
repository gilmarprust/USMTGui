using UsmtGui.Domain.Users;

namespace UsmtGui.Application.Abstractions;

public interface IUserProfileProvider
{
    /// <summary>Lista os perfis da máquina (sem contas de sistema).</summary>
    Task<IReadOnlyList<UserProfile>> GetProfilesAsync(CancellationToken cancellationToken = default);
}
