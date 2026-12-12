namespace ProtectYou.Infrastructure.Queries;

internal static class UserQueries
{
    private const string SelectUser = """
        SELECT UserId, Name, Email, PhoneNumber, UserType
        FROM dbo.[User]
        """;

    public const string GetById = $"""
        {SelectUser}
        WHERE UserId = @UserId;
        """;

    public const string GetByEmail = $"""
        {SelectUser}
        WHERE Email = @Email;
        """;

    public const string GetByUserType = $"""
        {SelectUser}
        WHERE UserType = @UserType
        ORDER BY Name;
        """;
}
