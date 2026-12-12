namespace ProtectYou.Application.Interfaces;

/// <summary>
/// Controls the database transaction shared by all repositories in the current request scope.
/// </summary>
/// <remarks>
/// Typical usage:
/// <code>
/// await unitOfWork.BeginTransactionAsync(cancellationToken);
/// try
/// {
///     // repository calls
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
    bool HasActiveTransaction { get; }

    /// <exception cref="InvalidOperationException">A transaction is already active.</exception>
    Task BeginTransactionAsync(CancellationToken cancellationToken = default);

    /// <exception cref="InvalidOperationException">No transaction is active.</exception>
    Task CommitAsync(CancellationToken cancellationToken = default);

    /// <exception cref="InvalidOperationException">No transaction is active.</exception>
    Task RollbackAsync(CancellationToken cancellationToken = default);
}
