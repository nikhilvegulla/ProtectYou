using ProtectYou.Application.Interfaces;
using ProtectYou.Infrastructure.Data;

namespace ProtectYou.Infrastructure.UnitOfWork;

/// <summary>
/// Application-facing entry point for transactional work. Transaction mechanics live in
/// <see cref="ProtectYouDbContext"/>, which repositories in the same scope also share.
/// </summary>
public sealed class UnitOfWork : IUnitOfWork
{
    private readonly ProtectYouDbContext _dbContext;

    public UnitOfWork(ProtectYouDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public bool HasActiveTransaction => _dbContext.HasActiveTransaction;

    public Task BeginTransactionAsync(CancellationToken cancellationToken = default) =>
        _dbContext.BeginTransactionAsync(cancellationToken);

    public Task CommitAsync(CancellationToken cancellationToken = default) =>
        _dbContext.CommitTransactionAsync(cancellationToken);

    public Task RollbackAsync(CancellationToken cancellationToken = default) =>
        _dbContext.RollbackTransactionAsync(cancellationToken);
}
