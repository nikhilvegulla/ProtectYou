namespace ProtectYou.Application.DTOs;

/// <summary>
/// Outcome of an application-service call: a value, input validation errors keyed by request field,
/// or a <see cref="ServiceError"/> for a missing resource or a business/state conflict. These are
/// expected outcomes, so they are returned rather than thrown.
/// </summary>
public sealed class ServiceResult<T>
{
    private static readonly IReadOnlyDictionary<string, string[]> NoErrors = new Dictionary<string, string[]>();

    private ServiceResult(
        ServiceResultStatus status,
        T? value,
        IReadOnlyDictionary<string, string[]> validationErrors,
        ServiceError? error)
    {
        Status = status;
        Value = value;
        ValidationErrors = validationErrors;
        Error = error;
    }

    public ServiceResultStatus Status { get; }

    /// <summary>Set only when <see cref="Succeeded"/> is <c>true</c>.</summary>
    public T? Value { get; }

    /// <summary>Non-empty only when <see cref="Status"/> is <see cref="ServiceResultStatus.Invalid"/>.</summary>
    public IReadOnlyDictionary<string, string[]> ValidationErrors { get; }

    /// <summary>
    /// Set only when <see cref="Status"/> is <see cref="ServiceResultStatus.NotFound"/> or
    /// <see cref="ServiceResultStatus.Conflict"/>.
    /// </summary>
    public ServiceError? Error { get; }

    public bool Succeeded => Status == ServiceResultStatus.Success;

    public static ServiceResult<T> Success(T value) => new(ServiceResultStatus.Success, value, NoErrors, null);

    public static ServiceResult<T> Invalid(IReadOnlyDictionary<string, string[]> validationErrors)
    {
        ArgumentNullException.ThrowIfNull(validationErrors);

        if (validationErrors.Count == 0)
        {
            throw new ArgumentException("At least one validation error is required.", nameof(validationErrors));
        }

        return new ServiceResult<T>(ServiceResultStatus.Invalid, default, validationErrors, null);
    }

    public static ServiceResult<T> Invalid(string field, string message) =>
        Invalid(new Dictionary<string, string[]> { [field] = [message] });

    public static ServiceResult<T> NotFound(ServiceError error)
    {
        ArgumentNullException.ThrowIfNull(error);
        return new ServiceResult<T>(ServiceResultStatus.NotFound, default, NoErrors, error);
    }

    public static ServiceResult<T> Conflict(ServiceError error)
    {
        ArgumentNullException.ThrowIfNull(error);
        return new ServiceResult<T>(ServiceResultStatus.Conflict, default, NoErrors, error);
    }
}
