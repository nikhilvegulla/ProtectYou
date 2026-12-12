using AutoMapper;
using ProtectYou.Application.Interfaces.Repositories;
using ProtectYou.Core.Entities;
using ProtectYou.Infrastructure.Data;
using ProtectYou.Infrastructure.Models;
using ProtectYou.Infrastructure.Queries;

namespace ProtectYou.Infrastructure.Repositories;

public sealed class PolicyRepository : IPolicyRepository
{
    private readonly ProtectYouDbContext _dbContext;
    private readonly IMapper _mapper;

    public PolicyRepository(ProtectYouDbContext dbContext, IMapper mapper)
    {
        _dbContext = dbContext;
        _mapper = mapper;
    }

    public async Task<Policy?> GetByIdAsync(Guid policyId, CancellationToken cancellationToken = default)
    {
        DbPolicy? row = await _dbContext.QuerySingleOrDefaultAsync<DbPolicy>(
            PolicyQueries.GetById, new { PolicyId = policyId }, cancellationToken);

        return row is null ? null : _mapper.Map<Policy>(row);
    }

    public async Task<Policy?> GetByPolicyNumberAsync(string policyNumber, CancellationToken cancellationToken = default)
    {
        DbPolicy? row = await _dbContext.QuerySingleOrDefaultAsync<DbPolicy>(
            PolicyQueries.GetByPolicyNumber, new { PolicyNumber = policyNumber }, cancellationToken);

        return row is null ? null : _mapper.Map<Policy>(row);
    }

    public async Task<IReadOnlyList<Policy>> GetByUserIdAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        IReadOnlyList<DbPolicy> rows = await _dbContext.QueryAsync<DbPolicy>(
            PolicyQueries.GetByUserId, new { UserId = userId }, cancellationToken);

        return _mapper.Map<List<Policy>>(rows);
    }
}
