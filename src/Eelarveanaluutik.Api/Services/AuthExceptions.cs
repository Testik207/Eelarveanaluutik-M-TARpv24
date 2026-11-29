namespace Eelarveanaluutik.Api.Services;

public sealed class EmailConflictException() : Exception("An account with this email already exists.");

public sealed class InvalidCredentialsException() : Exception("Email or password is incorrect.");

public sealed class RequestValidationException(IDictionary<string, string[]> errors) : Exception("One or more validation errors occurred.")
{
    public IDictionary<string, string[]> Errors { get; } = errors;
}
