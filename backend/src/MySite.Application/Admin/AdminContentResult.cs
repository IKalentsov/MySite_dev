namespace MySite.Application.Admin;

/// <summary>The outcome category of an admin content scenario.</summary>
public enum AdminContentStatus
{
    Success,
    NotFound,
    ValidationFailed,
    Conflict
}

/// <summary>An admin content answer: the value, or the expected failure with its field errors.</summary>
/// <typeparam name="T">The shape of the successful value.</typeparam>
public sealed class AdminContentResult<T>
{
    internal AdminContentResult(
        AdminContentStatus status,
        T? value,
        IReadOnlyDictionary<string, string[]> errors)
    {
        Status = status;
        Value = value;
        Errors = errors;
    }

    public AdminContentStatus Status { get; }

    public T? Value { get; }

    public IReadOnlyDictionary<string, string[]> Errors { get; }
}

/// <summary>Creates admin content results without putting static members on a generic type.</summary>
public static class AdminContentResults
{
    private static readonly IReadOnlyDictionary<string, string[]> NoErrors =
        new Dictionary<string, string[]>(StringComparer.Ordinal);

    public static AdminContentResult<T> Success<T>(T value) =>
        new(AdminContentStatus.Success, value, NoErrors);

    public static AdminContentResult<T> NotFound<T>() =>
        new(AdminContentStatus.NotFound, default, NoErrors);

    public static AdminContentResult<T> Invalid<T>(IReadOnlyDictionary<string, string[]> errors) =>
        new(AdminContentStatus.ValidationFailed, default, errors);

    public static AdminContentResult<T> Conflict<T>(string field, string message) =>
        new(
            AdminContentStatus.Conflict,
            default,
            new Dictionary<string, string[]>(StringComparer.Ordinal) { [field] = [message] });
}
