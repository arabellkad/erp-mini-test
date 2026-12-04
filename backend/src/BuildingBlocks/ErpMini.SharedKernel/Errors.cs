namespace ErpMini.SharedKernel;

/// <summary>How an error maps to a transport-level outcome (HTTP status).</summary>
public enum ErrorKind
{
    Validation,
    NotFound,
    Conflict,
    Forbidden,
    Unauthorized,
}

/// <summary>
/// A stable, language-neutral error. <see cref="Code"/> is what clients translate
/// (e.g. <c>accounting.entry.unbalanced</c>); <see cref="Message"/> is an English fallback.
/// </summary>
public sealed record Error(string Code, string Message, ErrorKind Kind = ErrorKind.Validation)
{
    public Error WithMessage(string message) => this with { Message = message };
}

/// <summary>Thrown when a business rule is violated.</summary>
public sealed class DomainException(Error error, IReadOnlyDictionary<string, object?>? details = null)
    : Exception(error.Message)
{
    public Error Error { get; } = error;
    public IReadOnlyDictionary<string, object?> Details { get; } = details ?? new Dictionary<string, object?>();
}

public static class Errors
{
    public static class Tenant
    {
        public static readonly Error NotSelected =
            new("tenant.not_selected", "No company is selected. Send the X-Company-Id header.", ErrorKind.Validation);
        public static readonly Error NotMember =
            new("tenant.not_member", "The user is not a member of the selected company.", ErrorKind.Forbidden);
    }

    public static class Auth
    {
        public static readonly Error NotAuthenticated =
            new("auth.not_authenticated", "Authentication is required.", ErrorKind.Unauthorized);
    }

    public static Error NotFound(string entity) =>
        new($"{entity}.not_found", $"The requested {entity.Replace('.', ' ')} was not found.", ErrorKind.NotFound);
}
