using System.Data.Common;
using Dapper;
using ProtectYou.Application.Interfaces.Repositories;
using ProtectYou.Core.Entities;
using ProtectYou.Infrastructure.Data;

namespace ProtectYou.Infrastructure.Repositories;

public sealed class ClaimHistoryRepository : IClaimHistoryRepository
{
    private const string SelectByClaimId = """
        SELECT ClaimHistoryId, ClaimId, ActionTakenBy, FieldName, OldValue, NewValue, ActionTakenOn
        FROM dbo.ClaimHistory
        WHERE ClaimId = @ClaimId
        ORDER BY ActionTakenOn, ClaimHistoryId;
        """;

    private const string InsertHistory = """
        INSERT INTO dbo.ClaimHistory (ClaimHistoryId, ClaimId, ActionTakenBy, FieldName, OldValue, NewValue)
        OUTPUT INSERTED.ActionTakenOn
        VALUES (@ClaimHistoryId, @ClaimId, @ActionTakenBy, @FieldName, @OldValue, @NewValue);
        """;

    private readonly ProtectYouDbContext _dbContext;

    public ClaimHistoryRepository(ProtectYouDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<IReadOnlyList<ClaimHistory>> GetByClaimIdAsync(Guid claimId, CancellationToken cancellationToken = default)
    {
        DbConnection connection = await _dbContext.GetOpenConnectionAsync(cancellationToken);

        IEnumerable<ClaimHistory> history = await connection.QueryAsync<ClaimHistory>(_dbContext.CreateCommand(
            SelectByClaimId,
            new { ClaimId = claimId },
            cancellationToken));

        return history.AsList();
    }

    public async Task CreateAsync(ClaimHistory history, CancellationToken cancellationToken = default)
    {
        if (history.ClaimHistoryId == Guid.Empty)
        {
            history.ClaimHistoryId = Guid.NewGuid();
        }

        DbConnection connection = await _dbContext.GetOpenConnectionAsync(cancellationToken);

        history.ActionTakenOn = await connection.QuerySingleAsync<DateTime>(
            _dbContext.CreateCommand(InsertHistory, history, cancellationToken));
    }
}
