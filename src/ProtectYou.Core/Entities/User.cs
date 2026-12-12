using ProtectYou.Core.Enums;

namespace ProtectYou.Core.Entities;

public sealed class User
{
    public Guid UserId { get; set; }

    public string Name { get; set; } = string.Empty;

    public string Email { get; set; } = string.Empty;

    public string? PhoneNumber { get; set; }

    public UserType UserType { get; set; }
}
