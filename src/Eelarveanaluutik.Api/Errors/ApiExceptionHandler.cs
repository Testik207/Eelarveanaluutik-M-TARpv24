using Eelarveanaluutik.Api.Services;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace Eelarveanaluutik.Api.Errors;

public class ApiExceptionHandler(ILogger<ApiExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext context, Exception exception, CancellationToken cancellationToken)
    {
        if (exception is OperationCanceledException && context.RequestAborted.IsCancellationRequested) return false;
        var status = exception switch
        {
            RequestValidationException => StatusCodes.Status400BadRequest,
            InvalidCredentialsException => StatusCodes.Status401Unauthorized,
            EmailConflictException or CategoryNameConflictException or CategoryInUseException => StatusCodes.Status409Conflict,
            RecordNotFoundException => StatusCodes.Status404NotFound,
            ArgumentException => StatusCodes.Status400BadRequest,
            BadHttpRequestException badRequest => badRequest.StatusCode,
            _ => StatusCodes.Status500InternalServerError
        };
        if (status >= 500) logger.LogError(exception, "Unhandled request error at {Path}", context.Request.Path);
        else logger.LogWarning("Request returned {StatusCode} at {Path}", status, context.Request.Path);

        ProblemDetails problem = exception is RequestValidationException validation
            ? new ValidationProblemDetails(validation.Errors) { Title = validation.Message }
            : new ProblemDetails { Title = status >= 500 ? "An unexpected error occurred." : exception.Message };
        problem.Status = status;
        problem.Instance = context.Request.Path;
        problem.Extensions["traceId"] = context.TraceIdentifier;
        context.Response.StatusCode = status;
        if (problem is ValidationProblemDetails validationProblem)
            await context.Response.WriteAsJsonAsync(validationProblem, options: null, contentType: "application/problem+json", cancellationToken);
        else
            await context.Response.WriteAsJsonAsync(problem, options: null, contentType: "application/problem+json", cancellationToken);
        return true;
    }
}
