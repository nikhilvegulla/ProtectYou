using Microsoft.Extensions.DependencyInjection;
using ProtectYou.Application.Interfaces;
using ProtectYou.Application.Interfaces.Repositories;
using ProtectYou.Core.Entities;
using ProtectYou.Infrastructure.Data;
using InfrastructureUnitOfWork = ProtectYou.Infrastructure.UnitOfWork.UnitOfWork;

namespace ProtectYou.Infrastructure.Tests.Integration;

/// <summary>A fixed current user for the services under test.</summary>
internal sealed class TestUserContext(Guid userId) : IUserContext
{
    public Guid? UserId { get; } = userId;
}

internal static class TestUnitOfWork
{
    /// <summary>A unit of work over the scope's context and repositories, with optional replacements.</summary>
    public static IUnitOfWork Create(
        IServiceProvider services,
        IClaimRepository? claims = null,
        IClaimHistoryRepository? history = null,
        IDocumentRepository? documents = null) => new InfrastructureUnitOfWork(
            services.GetRequiredService<ProtectYouDbContext>(),
            services.GetRequiredService<IUserRepository>(),
            services.GetRequiredService<IPolicyRepository>(),
            claims ?? services.GetRequiredService<IClaimRepository>(),
            history ?? services.GetRequiredService<IClaimHistoryRepository>(),
            services.GetRequiredService<IClaimPaymentRepository>(),
            documents ?? services.GetRequiredService<IDocumentRepository>());
}

/// <summary>
/// Makes the history insert fail inside SQL Server (a foreign-key violation on an unknown acting
/// user) after the claim update has already run in the same transaction.
/// </summary>
internal sealed class ForeignKeyViolatingHistoryRepository(IClaimHistoryRepository inner) : IClaimHistoryRepository
{
    public bool InsertAttempted { get; private set; }

    public Task CreateAsync(ClaimHistory history, CancellationToken cancellationToken = default)
    {
        InsertAttempted = true;
        history.ActionTakenBy = Guid.NewGuid();
        return inner.CreateAsync(history, cancellationToken);
    }

    public Task<IReadOnlyList<ClaimHistory>> GetByClaimIdAsync(Guid claimId, CancellationToken cancellationToken = default) =>
        inner.GetByClaimIdAsync(claimId, cancellationToken);
}
