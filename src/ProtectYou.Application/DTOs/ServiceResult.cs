namespace ProtectYou.Application.DTOs;

/// <summary>
/// Outcome of an application-service call: either a value or input validation errors keyed by
/// request field. Validation failures are expected outcomes, so they are returned rather than thrown.
/// </summary>
public sealed class ServiceResult<T>
{
    private static readonly IReadOnlyDictionary<string, string[]> NoErrors = new Dictionary<string, string[]>();

    private ServiceResult(T? value, IReadOnlyDictionary<string, string[]> validationErrors)
    {
        Value = value;
        ValidationErrors = validationErrors;
    }

    /// <summary>Set only when <see cref="Succeeded"/> is <c>true</c>.</summary>
    public T? Value { get; }

    public IReadOnlyDictionary<string, string[]> ValidationErrors { get; }

    public bool Succeeded => ValidationErrors.Count == 0;

    public static ServiceResult<T> Success(T value) => new(value, NoErrors);

    public static ServiceResult<T> Invalid(IReadOnlyDictionary<string, string[]> validationErrors)
    {
        ArgumentNullException.ThrowIfNull(validationErrors);

        if (validationErrors.Count == 0)
        {
            throw new ArgumentException("At least one validation error is required.", nameof(validationErrors));
        }

        return new ServiceResult<T>(default, validationErrors);
    }
}
