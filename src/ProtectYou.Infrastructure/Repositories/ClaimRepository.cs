using AutoMapper;
using ProtectYou.Application.Interfaces.Repositories;
using ProtectYou.Core.Entities;
using ProtectYou.Core.Enums;
using ProtectYou.Infrastructure.Data;
using ProtectYou.Infrastructure.Models;
using ProtectYou.Infrastructure.Queries;

namespace ProtectYou.Infrastructure.Repositories;

public sealed class ClaimRepository : IClaimRepository
{
    private readonly ProtectYouDbContext _dbContext;
    private readonly IMapper _mapper;

    public ClaimRepository(ProtectYouDbContext dbContext, IMapper mapper)
    {
        _dbContext = dbContext;
        _mapper = mapper;
    }

    public async Task<Claim?> GetByIdAsync(Guid claimId, CancellationToken cancellationToken = default)
    {
        DbClaim? row = await _dbContext.QuerySingleOrDefaultAsync<DbClaim>(
            ClaimQueries.GetById, new { ClaimId = claimId }, cancellationToken);

        return row is null ? null : _mapper.Map<Claim>(row);
    }

    public async Task<Claim?> GetByClaimNumberAsync(string claimNumber, CancellationToken cancellationToken = default)
    {
        DbClaim? row = await _dbContext.QuerySingleOrDefaultAsync<DbClaim>(
            ClaimQueries.GetByClaimNumber, new { ClaimNumber = claimNumber }, cancellationToken);

        return row is null ? null : _mapper.Map<Claim>(row);
    }

    public async Task<IReadOnlyList<Claim>> GetClaimsByAdjusterAsync(Guid adjusterId, CancellationToken cancellationToken = default)
    {
        IReadOnlyList<DbClaim> rows = await _dbContext.QueryAsync<DbClaim>(
            ClaimQueries.GetByAdjuster, new { AdjusterId = adjusterId }, cancellationToken);

        return _mapper.Map<List<Claim>>(rows);
    }

    public async Task<IReadOnlyList<Claim>> GetClaimsByStatusAsync(ClaimStatus status, CancellationToken cancellationToken = default)
    {
        IReadOnlyList<DbClaim> rows = await _dbContext.QueryAsync<DbClaim>(
            ClaimQueries.GetByStatus, new { Status = (short)status }, cancellationToken);

        return _mapper.Map<List<Claim>>(rows);
    }

    public async Task CreateAsync(Claim claim, CancellationToken cancellationToken = default)
    {
        if (claim.ClaimId == Guid.Empty)
        {
            claim.ClaimId = Guid.NewGuid();
        }

        DbClaim parameters = _mapper.Map<DbClaim>(claim);
        InsertedClaim inserted = await _dbContext.QuerySingleAsync<InsertedClaim>(
            ClaimQueries.Insert, parameters, cancellationToken);

        claim.CreatedOn = inserted.CreatedOn;
        claim.RowVersion = inserted.RowVersion;
    }

    public async Task<bool> UpdateAsync(Claim claim, CancellationToken cancellationToken = default)
    {
        DbClaim parameters = _mapper.Map<DbClaim>(claim);
        UpdatedClaim? updated = await _dbContext.QuerySingleOrDefaultAsync<UpdatedClaim>(
            ClaimQueries.Update, parameters, cancellationToken);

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
