namespace ProtectYou.Infrastructure.Models;

/// <summary>Row shape of dbo.[User]. UserType is the SMALLINT value, not the enum name.</summary>
internal sealed class DbUser
{
    public Guid UserId { get; set; }

    public string Name { get; set; } = string.Empty;

    public string Email { get; set; } = string.Empty;

    public string? PhoneNumber { get; set; }

    public short UserType { get; set; }
}
