namespace ProtectYou.Infrastructure.Queries;

internal static class ClaimPaymentQueries
{
    private const string SelectPayment = """
        SELECT PaymentId, ClaimId, Amount, PaymentStatus, PaymentDate, PaymentReference, CreatedOn
        FROM dbo.ClaimPayment
        """;

    public const string GetById = $"""
        {SelectPayment}
        WHERE PaymentId = @PaymentId;
        """;

    public const string GetByClaimId = $"""
        {SelectPayment}
        WHERE ClaimId = @ClaimId
        ORDER BY CreatedOn, PaymentId;
        """;

    public const string GetAmountByClaimIdAndStatus = """
        SELECT ISNULL(SUM(Amount), 0)
        FROM dbo.ClaimPayment
        WHERE ClaimId = @ClaimId
          AND PaymentStatus = @PaymentStatus;
        """;

    public const string Insert = """
        INSERT INTO dbo.ClaimPayment (PaymentId, ClaimId, Amount, PaymentStatus, PaymentDate, PaymentReference)
        OUTPUT INSERTED.CreatedOn
        VALUES (@PaymentId, @ClaimId, @Amount, @PaymentStatus, @PaymentDate, @PaymentReference);
        """;

    public const string UpdateStatus = """
        UPDATE dbo.ClaimPayment
        SET PaymentStatus = @PaymentStatus,
            PaymentDate = @PaymentDate,
            PaymentReference = @PaymentReference
        WHERE PaymentId = @PaymentId;
        """;
}
