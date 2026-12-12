using System.Data.Common;
using Dapper;
using ProtectYou.Application.Interfaces.Repositories;
using ProtectYou.Core.Entities;
using ProtectYou.Infrastructure.Data;

namespace ProtectYou.Infrastructure.Repositories;

public sealed class PolicyRepository : IPolicyRepository
{
    private const string SelectPolicy = """
        SELECT PolicyId, StartDate, UserId, PolicyNumber, PolicyName, CoverageAmount, EndDate, CurrencyCode, PolicyStatus
        FROM dbo.Policy
        """;

    private readonly ProtectYouDbContext _dbContext;

    public PolicyRepository(ProtectYouDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<Policy?> GetByIdAsync(Guid policyId, CancellationToken cancellationToken = default)
    {
        DbConnection connection = await _dbContext.GetOpenConnectionAsync(cancellationToken);

        return await connection.QuerySingleOrDefaultAsync<Policy>(_dbContext.CreateCommand(
            $"{SelectPolicy} WHERE PolicyId = @PolicyId;",
            new { PolicyId = policyId },
            cancellationToken));
    }

    public async Task<Policy?> GetByPolicyNumberAsync(string policyNumber, CancellationToken cancellationToken = default)
    {
        DbConnection connection = await _dbContext.GetOpenConnectionAsync(cancellationToken);

        return await connection.QuerySingleOrDefaultAsync<Policy>(_dbContext.CreateCommand(
            $"{SelectPolicy} WHERE PolicyNumber = @PolicyNumber;",
            new { PolicyNumber = policyNumber },
            cancellationToken));
    }

    public async Task<IReadOnlyList<Policy>> GetByUserIdAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        DbConnection connection = await _dbContext.GetOpenConnectionAsync(cancellationToken);

        IEnumerable<Policy> policies = await connection.QueryAsync<Policy>(_dbContext.CreateCommand(
            $"{SelectPolicy} WHERE UserId = @UserId ORDER BY StartDate DESC;",
            new { UserId = userId },
            cancellationToken));

        return policies.AsList();
    }
}
