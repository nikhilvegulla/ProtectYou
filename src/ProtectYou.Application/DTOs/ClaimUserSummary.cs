namespace ProtectYou.Application.DTOs;

/// <summary>A person linked to a claim (claimant or adjuster).</summary>
public sealed class ClaimUserSummary
{
    public Guid UserId { get; init; }

    public string Name { get; init; } = string.Empty;

    public string Email { get; init; } = string.Empty;
}
