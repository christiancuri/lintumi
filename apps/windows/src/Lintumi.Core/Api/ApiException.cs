namespace Lintumi.Core;

public enum ApiError
{
    /// <summary>The server answered with a code of the contract.</summary>
    Server,

    /// <summary>This PC is no longer linked. Nothing but linking again helps.</summary>
    SessionEnded,

    BadResponse,
}

public sealed class ApiException : Exception
{
    private ApiException(ApiError error, int status = 0, string code = "")
        : base(FormattableString.Invariant($"api: {error} {status}"))
    {
        Error = error;
        Status = status;
        Code = code;
    }

    public ApiError Error { get; }

    /// <summary>For <see cref="ApiError.Server"/>, as <see cref="Code"/>. Zero otherwise.</summary>
    public int Status { get; }

    /// <summary>One of <c>contract/errors.ts</c>, or <c>unknown</c>.</summary>
    public string Code { get; }

    internal static ApiException Server(int status, string code) => new(ApiError.Server, status, code);

    internal static ApiException SessionEnded() => new(ApiError.SessionEnded);

    internal static ApiException BadResponse() => new(ApiError.BadResponse);
}
