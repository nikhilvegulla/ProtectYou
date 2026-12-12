using System.Data.Common;
using Dapper;
using ProtectYou.Application.Interfaces.Repositories;
using ProtectYou.Core.Entities;
using ProtectYou.Core.Enums;
using ProtectYou.Infrastructure.Data;

namespace ProtectYou.Infrastructure.Repositories;

public sealed class ClaimPaymentRepository : IClaimPaymentRepository
{
    private const string SelectPayment = """
        SELECT PaymentId, ClaimId, Amount, PaymentStatus, PaymentDate, PaymentReference, CreatedOn
        FROM dbo.ClaimPayment
        """;

    private const string SelectCompletedAmount = """
        SELECT ISNULL(SUM(Amount), 0)
        FROM dbo.ClaimPayment
        WHERE ClaimId = @ClaimId
          AND PaymentStatus = @PaymentStatus;
        """;

    private const string InsertPayment = """
        INSERT INTO dbo.ClaimPayment (PaymentId, ClaimId, Amount, PaymentStatus, PaymentDate, PaymentReference)
        OUTPUT INSERTED.CreatedOn
        VALUES (@PaymentId, @ClaimId, @Amount, @PaymentStatus, @PaymentDate, @PaymentReference);
        """;

    private const string UpdatePaymentStatus = """
        UPDATE dbo.ClaimPayment
        SET PaymentStatus = @PaymentStatus,
            PaymentDate = @PaymentDate,
            PaymentReference = @PaymentReference
        WHERE PaymentId = @PaymentId;
        """;

    private readonly ProtectYouDbContext _dbContext;

    public ClaimPaymentRepository(ProtectYouDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<ClaimPayment?> GetByIdAsync(Guid paymentId, CancellationToken cancellationToken = default)
    {
        DbConnection connection = await _dbContext.GetOpenConnectionAsync(cancellationToken);

        return await connection.QuerySingleOrDefaultAsync<ClaimPayment>(_dbContext.CreateCommand(
            $"{SelectPayment} WHERE PaymentId = @PaymentId;",
            new { PaymentId = paymentId },
            cancellationToken));
    }

    public async Task<IReadOnlyList<ClaimPayment>> GetByClaimIdAsync(Guid claimId, CancellationToken cancellationToken = default)
    {
        DbConnection connection = await _dbContext.GetOpenConnectionAsync(cancellationToken);

        IEnumerable<ClaimPayment> payments = await connection.QueryAsync<ClaimPayment>(_dbContext.CreateCommand(
            $"{SelectPayment} WHERE ClaimId = @ClaimId ORDER BY CreatedOn, PaymentId;",
            new { ClaimId = claimId },
            cancellationToken));

        return payments.AsList();
    }

    public async Task<decimal> GetCompletedAmountByClaimIdAsync(Guid claimId, CancellationToken cancellationToken = default)
    {
        DbConnection connection = await _dbContext.GetOpenConnectionAsync(cancellationToken);

        return await connection.ExecuteScalarAsync<decimal>(_dbContext.CreateCommand(
            SelectCompletedAmount,
            new { ClaimId = claimId, PaymentStatus = PaymentStatus.Completed },
            cancellationToken));
    }

    public async Task CreateAsync(ClaimPayment payment, CancellationToken cancellationToken = default)
    {
        if (payment.PaymentId == Guid.Empty)
        {
            payment.PaymentId = Guid.NewGuid();
        }

        DbConnection connection = await _dbContext.GetOpenConnectionAsync(cancellationToken);

        payment.CreatedOn = await connection.QuerySingleAsync<DateTime>(
            _dbContext.CreateCommand(InsertPayment, payment, cancellationToken));
    }

    public async Task<bool> UpdateStatusAsync(ClaimPayment payment, CancellationToken cancellationToken = default)
    {
        DbConnection connection = await _dbContext.GetOpenConnectionAsync(cancellationToken);

        int affectedRows = await connection.ExecuteAsync(
            _dbContext.CreateCommand(UpdatePaymentStatus, payment, cancellationToken));

        return affectedRows > 0;
    }
}
