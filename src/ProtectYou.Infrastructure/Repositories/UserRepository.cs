using AutoMapper;
using ProtectYou.Application.Interfaces.Repositories;
using ProtectYou.Core.Entities;
using ProtectYou.Core.Enums;
using ProtectYou.Infrastructure.Data;
using ProtectYou.Infrastructure.Models;
using ProtectYou.Infrastructure.Queries;

namespace ProtectYou.Infrastructure.Repositories;

public sealed class UserRepository : IUserRepository
{
    private readonly ProtectYouDbContext _dbContext;
    private readonly IMapper _mapper;

    public UserRepository(ProtectYouDbContext dbContext, IMapper mapper)
    {
        _dbContext = dbContext;
        _mapper = mapper;
    }

    public async Task<User?> GetByIdAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        DbUser? row = await _dbContext.QuerySingleOrDefaultAsync<DbUser>(
            UserQueries.GetById, new { UserId = userId }, cancellationToken);

        return row is null ? null : _mapper.Map<User>(row);
    }

    public async Task<User?> GetByEmailAsync(string email, CancellationToken cancellationToken = default)
    {
        DbUser? row = await _dbContext.QuerySingleOrDefaultAsync<DbUser>(
            UserQueries.GetByEmail, new { Email = email }, cancellationToken);

        return row is null ? null : _mapper.Map<User>(row);
    }

    public async Task<IReadOnlyList<User>> GetByUserTypeAsync(UserType userType, CancellationToken cancellationToken = default)
    {
        IReadOnlyList<DbUser> rows = await _dbContext.QueryAsync<DbUser>(
            UserQueries.GetByUserType, new { UserType = (short)userType }, cancellationToken);

        return _mapper.Map<List<User>>(rows);
    }
}
