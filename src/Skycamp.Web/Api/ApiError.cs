namespace Skycamp.Web.Api;

public enum ApiErrorKind
{
    Unexpected,
    Invalid,
    Unauthorized,
    Forbidden,
    NotFound,

    // The change is based on an older version than the stored one.
    Stale,

    // The API could not be reached or did not answer in time.
    Unavailable
}

public sealed record ApiError(ApiErrorKind Kind, string Message);
