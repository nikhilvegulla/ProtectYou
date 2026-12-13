using Microsoft.Extensions.Options;
using ProtectYou.Application.Interfaces;

namespace ProtectYou.API.Identity;

/// <summary>
/// Development stand-in for a logged-in user. Every request acts as the user configured in
/// <c>DevelopmentUser:UserId</c>. In the Development environment only, an <c>X-Adjuster-Id</c> header
/// overrides it, so a second adjuster can be tried without restarting the API.
/// This is not authentication: replace it with the authenticated user's claims when that is added.
/// </summary>
public sealed class DevelopmentUserContext : IUserContext
{
    public const string OverrideHeaderName = "X-Adjuster-Id";

    private readonly IOptions<DevelopmentUserOptions> _options;
    private readonly IHttpContextAccessor _httpContextAccessor;
    private readonly IHostEnvironment _environment;

    public DevelopmentUserContext(
        IOptions<DevelopmentUserOptions> options,
        IHttpContextAccessor httpContextAccessor,
        IHostEnvironment environment)
    {
        _options = options;
        _httpContextAccessor = httpContextAccessor;
        _environment = environment;
    }

    /// <summary>
    /// The override header's value when sent in Development (<c>null</c> if it is not a single,
    /// non-empty GUID), otherwise the configured user; <c>null</c> when neither is usable.
    /// </summary>
    public Guid? UserId
    {
        get
        {
            if (_environment.IsDevelopment()
                && _httpContextAccessor.HttpContext?.Request.Headers.TryGetValue(OverrideHeaderName, out var values) == true)
            {
                return values.Count == 1 && Guid.TryParse(values[0], out Guid headerUserId) && headerUserId != Guid.Empty
                    ? headerUserId
                    : null;
            }

            Guid? configuredUserId = _options.Value.UserId;
            return configuredUserId == Guid.Empty ? null : configuredUserId;
        }
    }
}
