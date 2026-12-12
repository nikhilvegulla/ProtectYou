using AutoMapper;
using ProtectYou.Application.Interfaces.Repositories;
using ProtectYou.Core.Entities;
using ProtectYou.Infrastructure.Data;
using ProtectYou.Infrastructure.Models;
using ProtectYou.Infrastructure.Queries;

namespace ProtectYou.Infrastructure.Repositories;

public sealed class ClaimHistoryRepository : IClaimHistoryRepository
{
    private readonly ProtectYouDbContext _dbContext;
    private readonly IMapper _mapper;

    public ClaimHistoryRepository(ProtectYouDbContext dbContext, IMapper mapper)
    {
        _dbContext = dbContext;
        _mapper = mapper;
    }

    public async Task<IReadOnlyList<ClaimHistory>> GetByClaimIdAsync(Guid claimId, CancellationToken cancellationToken = default)
    {
        IReadOnlyList<DbClaimHistory> rows = await _dbContext.QueryAsync<DbClaimHistory>(
            ClaimHistoryQueries.GetByClaimId, new { ClaimId = claimId }, cancellationToken);

        return _mapper.Map<List<ClaimHistory>>(rows);
    }

    public async Task CreateAsync(ClaimHistory history, CancellationToken cancellationToken = default)
    {
        if (history.ClaimHistoryId == Guid.Empty)
        {
            history.ClaimHistoryId = Guid.NewGuid();
        }

        DbClaimHistory parameters = _mapper.Map<DbClaimHistory>(history);
        history.ActionTakenOn = await _dbContext.QuerySingleAsync<DateTime>(
            ClaimHistoryQueries.Insert, parameters, cancellationToken);
    }
}
