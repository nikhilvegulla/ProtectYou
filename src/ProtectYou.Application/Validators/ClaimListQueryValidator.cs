using ProtectYou.Application.DTOs;

namespace ProtectYou.Application.Validators;

/// <summary>
/// Validates claim-list and claim status-count query parameters. Both share the same filter rules.
/// Error keys are the query parameter names.
/// </summary>
public sealed class ClaimListQueryValidator
{
    /// <returns>Errors keyed by parameter name; empty when the query is valid.</returns>
    public IReadOnlyDictionary<string, string[]> Validate(ClaimListQuery query)
    {
        ArgumentNullException.ThrowIfNull(query);

        var errors = new Dictionary<string, List<string>>();

        ValidateFilters(errors, query.AdjusterId, query.IncidentDateFrom, query.IncidentDateTo, query.ClaimNumber);

        if (query.ClaimStatus is { } status && !Enum.IsDefined(status))
        {
            AddError(errors, nameof(ClaimListQuery.ClaimStatus), $"'{(int)status}' is not a valid claim status.");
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

        return ToResult(errors);
    }

    /// <returns>Errors keyed by parameter name; empty when the query is valid.</returns>
    public IReadOnlyDictionary<string, string[]> Validate(ClaimStatusCountQuery query)
    {
        ArgumentNullException.ThrowIfNull(query);

        var errors = new Dictionary<string, List<string>>();
        ValidateFilters(errors, query.AdjusterId, query.IncidentDateFrom, query.IncidentDateTo, query.ClaimNumber);
        return ToResult(errors);
    }

    private static void ValidateFilters(
        Dictionary<string, List<string>> errors,
        Guid? adjusterId,
        DateOnly? incidentDateFrom,
        DateOnly? incidentDateTo,
        string? claimNumber)
    {
        if (adjusterId == Guid.Empty)
        {
            AddError(errors, nameof(ClaimListQuery.AdjusterId), "AdjusterId must not be an empty GUID.");
        }

        if (incidentDateFrom > incidentDateTo)
        {
            AddError(errors, nameof(ClaimListQuery.IncidentDateTo), "IncidentDateTo must be on or after IncidentDateFrom.");
        }

        if (claimNumber?.Trim().Length > ClaimListQuery.ClaimNumberMaxLength)
        {
            AddError(
                errors,
                nameof(ClaimListQuery.ClaimNumber),
                $"ClaimNumber must be at most {ClaimListQuery.ClaimNumberMaxLength} characters.");
        }
    }

    private static IReadOnlyDictionary<string, string[]> ToResult(Dictionary<string, List<string>> errors) =>
        errors.ToDictionary(entry => entry.Key, entry => entry.Value.ToArray());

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
