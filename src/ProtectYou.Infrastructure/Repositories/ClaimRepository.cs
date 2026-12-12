using System.Data.Common;
using Dapper;
using ProtectYou.Application.Interfaces.Repositories;
using ProtectYou.Core.Entities;
using ProtectYou.Core.Enums;
using ProtectYou.Infrastructure.Data;

namespace ProtectYou.Infrastructure.Repositories;

public sealed class ClaimRepository : IClaimRepository
{
    private const string SelectClaim = """
        SELECT ClaimId, ClaimNumber, ClaimedBy, Status, ClaimedAmount, PolicyId, IncidentDate, Description,
               CreatedOn, AdjusterId, EstimatedLiability, UpdatedOn, ApprovedAmount, RepairerEstimateAmount, RowVersion
        FROM dbo.Claim
        """;

    private const string InsertClaim = """
        INSERT INTO dbo.Claim
            (ClaimId, ClaimNumber, ClaimedBy, Status, ClaimedAmount, PolicyId, IncidentDate, Description,
             CreatedOn, AdjusterId, EstimatedLiability, ApprovedAmount, RepairerEstimateAmount)
        OUTPUT INSERTED.CreatedOn, INSERTED.RowVersion
        VALUES
            (@ClaimId, @ClaimNumber, @ClaimedBy, @Status, @ClaimedAmount, @PolicyId, @IncidentDate, @Description,
             SYSUTCDATETIME(), @AdjusterId, @EstimatedLiability, @ApprovedAmount, @RepairerEstimateAmount);
        """;

    private const string UpdateClaim = """
        UPDATE dbo.Claim
        SET Status = @Status,
            AdjusterId = @AdjusterId,
            EstimatedLiability = @EstimatedLiability,
            ApprovedAmount = @ApprovedAmount,
            RepairerEstimateAmount = @RepairerEstimateAmount,
            Description = @Description,
            UpdatedOn = SYSUTCDATETIME()
        OUTPUT INSERTED.UpdatedOn, INSERTED.RowVersion
        WHERE ClaimId = @ClaimId
          AND RowVersion = @RowVersion;
        """;

    private readonly ProtectYouDbContext _dbContext;

    public ClaimRepository(ProtectYouDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<Claim?> GetByIdAsync(Guid claimId, CancellationToken cancellationToken = default)
    {
        DbConnection connection = await _dbContext.GetOpenConnectionAsync(cancellationToken);

        return await connection.QuerySingleOrDefaultAsync<Claim>(_dbContext.CreateCommand(
            $"{SelectClaim} WHERE ClaimId = @ClaimId;",
            new { ClaimId = claimId },
            cancellationToken));
    }

    public async Task<Claim?> GetByClaimNumberAsync(string claimNumber, CancellationToken cancellationToken = default)
    {
        DbConnection connection = await _dbContext.GetOpenConnectionAsync(cancellationToken);

        return await connection.QuerySingleOrDefaultAsync<Claim>(_dbContext.CreateCommand(
            $"{SelectClaim} WHERE ClaimNumber = @ClaimNumber;",
            new { ClaimNumber = claimNumber },
            cancellationToken));
    }

    public async Task<IReadOnlyList<Claim>> GetClaimsByAdjusterAsync(Guid adjusterId, CancellationToken cancellationToken = default)
    {
        DbConnection connection = await _dbContext.GetOpenConnectionAsync(cancellationToken);

        IEnumerable<Claim> claims = await connection.QueryAsync<Claim>(_dbContext.CreateCommand(
            $"{SelectClaim} WHERE AdjusterId = @AdjusterId ORDER BY CreatedOn DESC, ClaimNumber;",
            new { AdjusterId = adjusterId },
            cancellationToken));

        return claims.AsList();
    }

    public async Task<IReadOnlyList<Claim>> GetClaimsByStatusAsync(ClaimStatus status, CancellationToken cancellationToken = default)
    {
        DbConnection connection = await _dbContext.GetOpenConnectionAsync(cancellationToken);

        IEnumerable<Claim> claims = await connection.QueryAsync<Claim>(_dbContext.CreateCommand(
            $"{SelectClaim} WHERE Status = @Status ORDER BY CreatedOn DESC, ClaimNumber;",
            new { Status = status },
            cancellationToken));

        return claims.AsList();
    }

    public async Task CreateAsync(Claim claim, CancellationToken cancellationToken = default)
    {
        if (claim.ClaimId == Guid.Empty)
        {
            claim.ClaimId = Guid.NewGuid();
        }

        DbConnection connection = await _dbContext.GetOpenConnectionAsync(cancellationToken);

        InsertedClaim inserted = await connection.QuerySingleAsync<InsertedClaim>(
            _dbContext.CreateCommand(InsertClaim, claim, cancellationToken));

        claim.CreatedOn = inserted.CreatedOn;
        claim.RowVersion = inserted.RowVersion;
    }

    public async Task<bool> UpdateAsync(Claim claim, CancellationToken cancellationToken = default)
    {
        DbConnection connection = await _dbContext.GetOpenConnectionAsync(cancellationToken);

        UpdatedClaim? updated = await connection.QuerySingleOrDefaultAsync<UpdatedClaim>(
            _dbContext.CreateCommand(UpdateClaim, claim, cancellationToken));

        if (updated is null)
        {
            return false;
        }

        claim.UpdatedOn = updated.UpdatedOn;
        claim.RowVersion = updated.RowVersion;
        return true;
    }

    private sealed class InsertedClaim
    {
        public DateTime CreatedOn { get; set; }

        public byte[] RowVersion { get; set; } = [];
    }

    private sealed class UpdatedClaim
    {
        public DateTime UpdatedOn { get; set; }

        public byte[] RowVersion { get; set; } = [];
    }
}
