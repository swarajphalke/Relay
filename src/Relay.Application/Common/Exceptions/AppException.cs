namespace Relay.Application.Common.Exceptions;

public abstract class AppException : Exception
{
    public int StatusCode { get; }
    public string Code { get; }

    protected AppException(string message, int statusCode, string code)
        : base(message)
    {
        StatusCode = statusCode;
        Code = code;
    }
}

public sealed class NotFoundException : AppException
{
    public NotFoundException(string message, string code = "not_found")
        : base(message, 404, code) { }
}

public sealed class ConflictException : AppException
{
    public ConflictException(string message, string code = "conflict")
        : base(message, 409, code) { }
}

public sealed class ForbiddenException : AppException
{
    public ForbiddenException(string message, string code = "forbidden")
        : base(message, 403, code) { }
}

public sealed class UnauthorizedException : AppException
{
    public UnauthorizedException(string message, string code = "unauthorized")
        : base(message, 401, code) { }
}

public sealed class ValidationAppException : AppException
{
    public IDictionary<string, string[]> Errors { get; }

    public ValidationAppException(IDictionary<string, string[]> errors)
        : base("One or more validation errors occurred.", 400, "validation_error")
    {
        Errors = errors;
    }
}
