using ProtectYou.Application.Interfaces;
using ProtectYou.Application.Interfaces.Repositories;
using ProtectYou.Infrastructure.Data;

namespace ProtectYou.Infrastructure.UnitOfWork;

/// <summary>
/// Application-facing entry point for transactional work. Transaction mechanics live in
/// <see cref="ProtectYouDbContext"/>, which the repositories in the same scope also share.
/// </summary>
public sealed class UnitOfWork : IUnitOfWork
{
    private readonly ProtectYouDbContext _dbContext;

    public UnitOfWork(
        ProtectYouDbContext dbContext,
        IUserRepository users,
        IPolicyRepository policies,
        IClaimRepository claims,
        IClaimHistoryRepository claimHistory,
        IClaimPaymentRepository claimPayments,
        IDocumentRepository documents)
    {
        _dbContext = dbContext;
        Users = users;
        Policies = policies;
        Claims = claims;
        ClaimHistory = claimHistory;
        ClaimPayments = claimPayments;
        Documents = documents;
    }

    public IUserRepository Users { get; }

    public IPolicyRepository Policies { get; }

    public IClaimRepository Claims { get; }

    public IClaimHistoryRepository ClaimHistory { get; }

    public IClaimPaymentRepository ClaimPayments { get; }

    public IDocumentRepository Documents { get; }

    public bool HasActiveTransaction => _dbContext.HasActiveTransaction;

    public Task BeginTransactionAsync(CancellationToken cancellationToken = default) =>
        _dbContext.BeginTransactionAsync(cancellationToken);

    public Task BeginTransactionAsync(System.Data.IsolationLevel isolationLevel, CancellationToken cancellationToken = default) =>
        _dbContext.BeginTransactionAsync(isolationLevel, cancellationToken);

    public Task CommitAsync(CancellationToken cancellationToken = default) =>
        _dbContext.CommitTransactionAsync(cancellationToken);

    public Task RollbackAsync(CancellationToken cancellationToken = default) =>
        _dbContext.RollbackTransactionAsync(cancellationToken);
}
