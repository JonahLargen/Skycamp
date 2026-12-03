namespace Skycamp.ApiService.Common.Errors;

public enum ErrorKind
{
    Invalid,
    Forbidden,
    NotFound,
    Conflict
}

// Clients rely on the code, so it must not change once released.
public sealed record DomainError(string Code, ErrorKind Kind, string Detail);

public sealed class DomainException(DomainError error) : Exception(error.Detail)
{
    public DomainError Error { get; } = error;
}
