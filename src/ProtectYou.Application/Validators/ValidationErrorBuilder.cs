namespace ProtectYou.Application.Validators;

/// <summary>
/// Collects field errors for the request validators and applies the checks they share (claim ID,
/// row version, reason, acting user and money amounts), so every endpoint words them the same way.
/// </summary>
internal sealed class ValidationErrorBuilder
{
    /// <summary>Error key for a missing or unusable acting-user identity.</summary>
    public const string ActingUserIdKey = "ActingUserId";

    /// <summary>Length of a SQL Server ROWVERSION value.</summary>
    public const int RowVersionLength = 8;

    /// <summary>Largest value a <c>DECIMAL(18,2)</c> column holds.</summary>
    public const decimal MaxAmount = 9_999_999_999_999_999.99m;

    private const string RowVersionKey = "RowVersion";

    private readonly Dictionary<string, List<string>> _errors = new();

    public void Add(string key, string message)
    {
        if (!_errors.TryGetValue(key, out List<string>? messages))
        {
            messages = [];
            _errors.Add(key, messages);
        }

        messages.Add(message);
    }

    public void ClaimId(Guid claimId)
    {
        if (claimId == Guid.Empty)
        {
            Add("ClaimId", "ClaimId must not be an empty GUID.");
        }
    }

    public void RowVersion(byte[]? rowVersion)
    {
        if (rowVersion is null || rowVersion.Length == 0)
        {
            Add(RowVersionKey, "RowVersion is required.");
        }
        else if (rowVersion.Length != RowVersionLength)
        {
            Add(RowVersionKey, "RowVersion must be the value returned with the claim, unchanged.");
        }
    }

    /// <summary>Optional free text; surrounding whitespace does not count towards the limit.</summary>
    public void OptionalText(string key, string? value, int maxLength)
    {
        if (value?.Trim().Length > maxLength)
        {
            Add(key, $"{key} must be at most {maxLength} characters.");
        }
    }

    public void ActingUser(Guid? actingUserId)
    {
        if (actingUserId is null || actingUserId == Guid.Empty)
        {
            Add(ActingUserIdKey, "The acting adjuster's user ID is required.");
        }
    }

    /// <summary>
    /// A money amount stored as <c>DECIMAL(18,2)</c>: at most two decimal places and within the column's
    /// range, so SQL Server never rounds or rejects it.
    /// </summary>
    /// <param name="required">Whether a missing value is an error.</param>
    /// <param name="allowZero"><c>true</c>: must not be negative. <c>false</c>: must be greater than zero.</param>
    public void Amount(string key, decimal? value, bool required, bool allowZero)
    {
        if (value is not { } amount)
        {
            if (required)
            {
                Add(key, $"{key} is required.");
            }

            return;
        }

        if (allowZero ? amount < 0m : amount <= 0m)
        {
            Add(key, allowZero ? $"{key} must not be negative." : $"{key} must be greater than zero.");
        }
        else if (decimal.Round(amount, 2) != amount)
        {
            Add(key, $"{key} must have at most two decimal places.");
        }
        else if (amount > MaxAmount)
        {
            Add(key, $"{key} must not exceed {MaxAmount}.");
        }
    }

    /// <returns>Errors keyed by field name; empty when nothing was added.</returns>
    public IReadOnlyDictionary<string, string[]> Build() =>
        _errors.ToDictionary(entry => entry.Key, entry => entry.Value.ToArray());
}
