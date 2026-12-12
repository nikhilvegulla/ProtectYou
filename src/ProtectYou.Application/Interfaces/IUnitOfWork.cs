using ProtectYou.Application.Interfaces.Repositories;

namespace ProtectYou.Application.Interfaces;

/// <summary>
/// Exposes the repositories of the current request scope and controls the database transaction
/// they all share.
/// </summary>
/// <remarks>
/// Typical usage:
/// <code>
/// await unitOfWork.BeginTransactionAsync(cancellationToken);
/// try
/// {
///     await unitOfWork.Claims.UpdateAsync(claim, cancellationToken);
///     await unitOfWork.ClaimHistory.CreateAsync(historyEntry, cancellationToken);
///     await unitOfWork.CommitAsync(cancellationToken);
/// }
/// catch
/// {
///     if (unitOfWork.HasActiveTransaction)
///     {
///         await unitOfWork.RollbackAsync(cancellationToken);
///     }
///     throw;
/// }
/// </code>
/// </remarks>
public interface IUnitOfWork
{
    IUserRepository Users { get; }

    IPolicyRepository Policies { get; }

    IClaimRepository Claims { get; }

    IClaimHistoryRepository ClaimHistory { get; }

    IClaimPaymentRepository ClaimPayments { get; }

    IDocumentRepository Documents { get; }

    bool HasActiveTransaction { get; }

    /// <exception cref="InvalidOperationException">A transaction is already active.</exception>
    Task BeginTransactionAsync(CancellationToken cancellationToken = default);

    /// <exception cref="InvalidOperationException">No transaction is active.</exception>
    Task CommitAsync(CancellationToken cancellationToken = default);

    /// <exception cref="InvalidOperationException">No transaction is active.</exception>
    Task RollbackAsync(CancellationToken cancellationToken = default);
}
