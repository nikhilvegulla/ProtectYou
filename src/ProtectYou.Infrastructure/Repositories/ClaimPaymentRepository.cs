using AutoMapper;
using ProtectYou.Application.Interfaces.Repositories;
using ProtectYou.Core.Entities;
using ProtectYou.Core.Enums;
using ProtectYou.Infrastructure.Data;
using ProtectYou.Infrastructure.Models;
using ProtectYou.Infrastructure.Queries;

namespace ProtectYou.Infrastructure.Repositories;

public sealed class ClaimPaymentRepository : IClaimPaymentRepository
{
    private readonly ProtectYouDbContext _dbContext;
    private readonly IMapper _mapper;

    public ClaimPaymentRepository(ProtectYouDbContext dbContext, IMapper mapper)
    {
        _dbContext = dbContext;
        _mapper = mapper;
    }

    public async Task<ClaimPayment?> GetByIdAsync(Guid paymentId, CancellationToken cancellationToken = default)
    {
        DbClaimPayment? row = await _dbContext.QuerySingleOrDefaultAsync<DbClaimPayment>(
            ClaimPaymentQueries.GetById, new { PaymentId = paymentId }, cancellationToken);

        return row is null ? null : _mapper.Map<ClaimPayment>(row);
    }

    public async Task<IReadOnlyList<ClaimPayment>> GetByClaimIdAsync(Guid claimId, CancellationToken cancellationToken = default)
    {
        IReadOnlyList<DbClaimPayment> rows = await _dbContext.QueryAsync<DbClaimPayment>(
            ClaimPaymentQueries.GetByClaimId, new { ClaimId = claimId }, cancellationToken);

        return _mapper.Map<List<ClaimPayment>>(rows);
    }

    public async Task<decimal> GetCompletedAmountByClaimIdAsync(Guid claimId, CancellationToken cancellationToken = default) =>
        await _dbContext.ExecuteScalarAsync<decimal>(
            ClaimPaymentQueries.GetAmountByClaimIdAndStatus,
            new { ClaimId = claimId, PaymentStatus = (short)PaymentStatus.Completed },
            cancellationToken);

    public async Task CreateAsync(ClaimPayment payment, CancellationToken cancellationToken = default)
    {
        if (payment.PaymentId == Guid.Empty)
        {
            payment.PaymentId = Guid.NewGuid();
        }

        DbClaimPayment parameters = _mapper.Map<DbClaimPayment>(payment);
        payment.CreatedOn = await _dbContext.QuerySingleAsync<DateTime>(
            ClaimPaymentQueries.Insert, parameters, cancellationToken);
    }

    public async Task<ClaimPaymentIdempotency?> GetIdempotencyAsync(
        Guid claimId,
        string idempotencyKey,
        CancellationToken cancellationToken = default)
    {
        DbClaimPaymentIdempotency? row = await _dbContext.QuerySingleOrDefaultAsync<DbClaimPaymentIdempotency>(
            ClaimPaymentQueries.GetIdempotency,
            new { ClaimId = claimId, IdempotencyKey = idempotencyKey },
            cancellationToken);

        return row is null ? null : _mapper.Map<ClaimPaymentIdempotency>(row);
    }

    public async Task CreateIdempotencyAsync(ClaimPaymentIdempotency record, CancellationToken cancellationToken = default)
    {
        DbClaimPaymentIdempotency parameters = _mapper.Map<DbClaimPaymentIdempotency>(record);
        record.CreatedOn = await _dbContext.QuerySingleAsync<DateTime>(
            ClaimPaymentQueries.InsertIdempotency, parameters, cancellationToken);
    }

    public async Task<bool> UpdateStatusAsync(
        ClaimPayment payment,
        PaymentStatus expectedStatus,
        CancellationToken cancellationToken = default)
    {
        DbClaimPayment row = _mapper.Map<DbClaimPayment>(payment);
        var parameters = new
        {
            row.PaymentId,
            row.ClaimId,
            row.PaymentStatus,
            row.PaymentDate,
            row.PaymentReference,
            ExpectedStatus = (short)expectedStatus
        };

        return await _dbContext.ExecuteAsync(ClaimPaymentQueries.UpdateStatus, parameters, cancellationToken) > 0;
    }
}
