using ProtectYou.Core.Entities;

namespace ProtectYou.Application.Interfaces.Repositories;

public interface IPolicyRepository
{
    /// <returns>The policy, or <c>null</c> if it does not exist.</returns>
    Task<Policy?> GetByIdAsync(Guid policyId, CancellationToken cancellationToken = default);

    /// <returns>The policy, or <c>null</c> if no policy has this number.</returns>
    Task<Policy?> GetByPolicyNumberAsync(string policyNumber, CancellationToken cancellationToken = default);

    /// <returns>The user's policies, most recent start date first.</returns>
    Task<IReadOnlyList<Policy>> GetByUserIdAsync(Guid userId, CancellationToken cancellationToken = default);
}
