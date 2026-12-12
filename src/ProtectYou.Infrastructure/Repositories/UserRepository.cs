using System.Data.Common;
using Dapper;
using ProtectYou.Application.Interfaces.Repositories;
using ProtectYou.Core.Entities;
using ProtectYou.Core.Enums;
using ProtectYou.Infrastructure.Data;

namespace ProtectYou.Infrastructure.Repositories;

public sealed class UserRepository : IUserRepository
{
    private const string SelectUser = """
        SELECT UserId, Name, Email, PhoneNumber, UserType
        FROM dbo.[User]
        """;

    private readonly ProtectYouDbContext _dbContext;

    public UserRepository(ProtectYouDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<User?> GetByIdAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        DbConnection connection = await _dbContext.GetOpenConnectionAsync(cancellationToken);

        return await connection.QuerySingleOrDefaultAsync<User>(_dbContext.CreateCommand(
            $"{SelectUser} WHERE UserId = @UserId;",
            new { UserId = userId },
            cancellationToken));
    }

    public async Task<User?> GetByEmailAsync(string email, CancellationToken cancellationToken = default)
    {
        DbConnection connection = await _dbContext.GetOpenConnectionAsync(cancellationToken);

        return await connection.QuerySingleOrDefaultAsync<User>(_dbContext.CreateCommand(
            $"{SelectUser} WHERE Email = @Email;",
            new { Email = email },
            cancellationToken));
    }

    public async Task<IReadOnlyList<User>> GetByUserTypeAsync(UserType userType, CancellationToken cancellationToken = default)
    {
        DbConnection connection = await _dbContext.GetOpenConnectionAsync(cancellationToken);

        IEnumerable<User> users = await connection.QueryAsync<User>(_dbContext.CreateCommand(
            $"{SelectUser} WHERE UserType = @UserType ORDER BY Name;",
            new { UserType = userType },
            cancellationToken));

        return users.AsList();
    }
}
