namespace ProtectYou.Application.DTOs;

public enum ServiceResultStatus
{
    Success,

    /// <summary>The request itself is invalid (HTTP 400).</summary>
    Invalid,

    /// <summary>The requested resource does not exist (HTTP 404).</summary>
    NotFound,

    /// <summary>A business rule or the resource's current state prevents the operation (HTTP 409).</summary>
    Conflict
}
