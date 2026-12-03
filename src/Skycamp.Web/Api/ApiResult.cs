using System.Diagnostics.CodeAnalysis;

namespace Skycamp.Web.Api;

public sealed class ApiResult
{
    public static ApiResult Success { get; } = new();

    [MemberNotNullWhen(false, nameof(Error))]
    public bool IsSuccess => Error is null;

    public ApiError? Error { get; init; }

    public static implicit operator ApiResult(ApiError error) => new() { Error = error };
}

public sealed class ApiResult<T>
{
    [MemberNotNullWhen(true, nameof(Data))]
    [MemberNotNullWhen(false, nameof(Error))]
    public bool IsSuccess => Error is null;

    public T? Data { get; init; }

    public ApiError? Error { get; init; }

    public static implicit operator ApiResult<T>(T data) => new() { Data = data };

    public static implicit operator ApiResult<T>(ApiError error) => new() { Error = error };

    public static implicit operator ApiResult(ApiResult<T> result) => new() { Error = result.Error };
}
