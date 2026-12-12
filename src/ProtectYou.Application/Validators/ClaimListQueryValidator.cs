using ProtectYou.Application.DTOs;

namespace ProtectYou.Application.Validators;

/// <summary>Validates claim-list query parameters. Error keys are the query parameter names.</summary>
public sealed class ClaimListQueryValidator
{
    /// <returns>Errors keyed by parameter name; empty when the query is valid.</returns>
    public IReadOnlyDictionary<string, string[]> Validate(ClaimListQuery query)
    {
        ArgumentNullException.ThrowIfNull(query);

        var errors = new Dictionary<string, List<string>>();

        if (query.AdjusterId == Guid.Empty)
        {
            AddError(errors, nameof(ClaimListQuery.AdjusterId), "AdjusterId must not be an empty GUID.");
        }

        if (query.ClaimStatus is { } status && !Enum.IsDefined(status))
        {
            AddError(errors, nameof(ClaimListQuery.ClaimStatus), $"'{(int)status}' is not a valid claim status.");
        }

        if (query.IncidentDateFrom > query.IncidentDateTo)
        {
            AddError(errors, nameof(ClaimListQuery.IncidentDateTo), "IncidentDateTo must be on or after IncidentDateFrom.");
        }

        if (query.ClaimNumber?.Trim().Length > ClaimListQuery.ClaimNumberMaxLength)
        {
            AddError(
                errors,
                nameof(ClaimListQuery.ClaimNumber),
                $"ClaimNumber must be at most {ClaimListQuery.ClaimNumberMaxLength} characters.");
        }

        if (query.PageNumber < 1)
        {
            AddError(errors, nameof(ClaimListQuery.PageNumber), "PageNumber must be 1 or greater.");
        }

        if (query.PageSize is < 1 or > ClaimListQuery.MaxPageSize)
        {
            AddError(
                errors,
                nameof(ClaimListQuery.PageSize),
                $"PageSize must be between 1 and {ClaimListQuery.MaxPageSize}.");
        }

        return errors.ToDictionary(entry => entry.Key, entry => entry.Value.ToArray());
    }

    private static void AddError(Dictionary<string, List<string>> errors, string key, string message)
    {
        if (!errors.TryGetValue(key, out List<string>? messages))
        {
            messages = [];
            errors.Add(key, messages);
        }

        messages.Add(message);
    }
}
