using ProtectYou.Application.DTOs;
using ProtectYou.Application.Interfaces;
using ProtectYou.Application.Validators;
using ProtectYou.Core.Entities;
using ProtectYou.Core.Enums;

namespace ProtectYou.Application.Services;

/// <summary>The check every claim change makes on the current user: it must be an existing adjuster.</summary>
internal static class ActingAdjuster
{
    public static async Task<bool> IsValidAsync(IUnitOfWork unitOfWork, Guid userId, CancellationToken cancellationToken)
    {
        User? user = await unitOfWork.Users.GetByIdAsync(userId, cancellationToken);
        return user is { UserType: UserType.Adjuster };
    }

    public static ServiceResult<T> Invalid<T>() => ServiceResult<T>.Invalid(
        ValidationErrorBuilder.ActingUserIdKey,
        "The acting user must be an existing adjuster.");
}
