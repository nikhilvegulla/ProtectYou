namespace ProtectYou.Infrastructure.Queries;

internal static class PolicyQueries
{
    private const string SelectPolicy = """
        SELECT PolicyId, StartDate, UserId, PolicyNumber, PolicyName, CoverageAmount, EndDate, CurrencyCode, PolicyStatus
        FROM dbo.Policy
        """;

    public const string GetById = $"""
        {SelectPolicy}
        WHERE PolicyId = @PolicyId;
        """;

    public const string GetByPolicyNumber = $"""
        {SelectPolicy}
        WHERE PolicyNumber = @PolicyNumber;
        """;

    public const string GetByUserId = $"""
        {SelectPolicy}
        WHERE UserId = @UserId
        ORDER BY StartDate DESC;
        """;
}
