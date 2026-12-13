using System.Data;
using ProtectYou.Application.DTOs;
using ProtectYou.Application.Interfaces;

namespace ProtectYou.Application.Services;

internal static class UnitOfWorkTransactions
{
    /// <summary>
    /// Runs <paramref name="work"/> in one transaction: commits when it succeeds, rolls back when it returns
    /// a failure or throws. The rollback after an exception ignores cancellation, so no partial change is
    /// left behind even when the request was cancelled.
    /// </summary>
    /// <param name="isolationLevel">
    /// <c>null</c> (the default, used by every write) for the connection's READ COMMITTED; or an explicit level,
    /// such as <see cref="IsolationLevel.Snapshot"/> for a consistent multi-query read.
    /// </param>
    public static async Task<ServiceResult<T>> ExecuteInTransactionAsync<T>(
        this IUnitOfWork unitOfWork,
        Func<Task<ServiceResult<T>>> work,
        CancellationToken cancellationToken,
        IsolationLevel? isolationLevel = null)
    {
        if (isolationLevel is { } level)
        {
            await unitOfWork.BeginTransactionAsync(level, cancellationToken);
        }
        else
        {
            await unitOfWork.BeginTransactionAsync(cancellationToken);
        }

        try
        {
            ServiceResult<T> result = await work();

            if (result.Succeeded)
            {
                await unitOfWork.CommitAsync(cancellationToken);
            }
            else
            {
                await unitOfWork.RollbackAsync(cancellationToken);
            }

            return result;
        }
        catch
        {
            if (unitOfWork.HasActiveTransaction)
            {
                await unitOfWork.RollbackAsync(CancellationToken.None);
            }

            throw;
        }
    }
}
