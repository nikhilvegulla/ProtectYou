namespace ProtectYou.Application.DTOs;

/// <summary>A not-found or conflict outcome.</summary>
/// <param name="Code">Stable, machine-readable code from <see cref="ServiceErrorCodes"/>.</param>
/// <param name="Title">Short summary that does not change between occurrences.</param>
/// <param name="Detail">Explanation specific to this occurrence.</param>
public sealed record ServiceError(string Code, string Title, string Detail);
