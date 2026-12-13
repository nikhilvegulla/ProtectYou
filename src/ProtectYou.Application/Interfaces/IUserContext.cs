namespace ProtectYou.Application.Interfaces;

/// <summary>
/// The user on whose behalf the current request runs. Authentication is out of scope for the MVP,
/// so the API supplies a development implementation (a configured user); when authentication is
/// added, only that implementation changes.
/// </summary>
public interface IUserContext
{
    /// <summary>The current user's ID, or <c>null</c> when no usable user is configured or supplied.</summary>
    Guid? UserId { get; }
}
