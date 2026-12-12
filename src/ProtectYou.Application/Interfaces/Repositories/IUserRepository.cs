using ProtectYou.Core.Entities;
using ProtectYou.Core.Enums;

namespace ProtectYou.Application.Interfaces.Repositories;

public interface IUserRepository
{
    /// <returns>The user, or <c>null</c> if it does not exist.</returns>
    Task<User?> GetByIdAsync(Guid userId, CancellationToken cancellationToken = default);

    /// <returns>The user, or <c>null</c> if no user has this email.</returns>
    Task<User?> GetByEmailAsync(string email, CancellationToken cancellationToken = default);

    /// <returns>Users of the given type, ordered by name.</returns>
    Task<IReadOnlyList<User>> GetByUserTypeAsync(UserType userType, CancellationToken cancellationToken = default);
}
