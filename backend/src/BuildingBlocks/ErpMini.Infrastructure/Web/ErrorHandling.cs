using ErpMini.SharedKernel;
using FluentValidation;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ErpMini.Infrastructure.Web;

/// <summary>
/// Turns business and validation errors into RFC 7807 responses with a stable <c>code</c>,
/// which the frontend translates. The backend stays language-neutral.
/// </summary>
public sealed class ErpExceptionHandler(IProblemDetailsService problemDetails) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        ProblemDetails? problem = exception switch
        {
            DomainException domain => FromError(domain.Error, domain.Details),
            ValidationException validation => FromValidation(validation),
            DbUpdateConcurrencyException => FromError(new Error(
                "concurrency.conflict", "The record was changed by someone else. Reload and try again.", ErrorKind.Conflict), null),
            // A unique index caught what the business checks did not (e.g. two concurrent requests).
            DbUpdateException { InnerException: Npgsql.PostgresException { SqlState: Npgsql.PostgresErrorCodes.UniqueViolation } } =>
                FromError(new Error("conflict.duplicate", "A record with the same key already exists.", ErrorKind.Conflict), null),
            BadHttpRequestException bad => FromError(new Error("request.invalid", bad.Message), null),
            _ => null,
        };

        if (problem is null)
        {
            return false;
        }

        httpContext.Response.StatusCode = problem.Status!.Value;
        return await problemDetails.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            ProblemDetails = problem,
            Exception = exception,
        });
    }

    private static ProblemDetails FromError(Error error, IReadOnlyDictionary<string, object?>? details)
    {
        var problem = new ProblemDetails
        {
            Status = error.Kind switch
            {
                ErrorKind.NotFound => StatusCodes.Status404NotFound,
                ErrorKind.Conflict => StatusCodes.Status409Conflict,
                ErrorKind.Forbidden => StatusCodes.Status403Forbidden,
                ErrorKind.Unauthorized => StatusCodes.Status401Unauthorized,
                _ => StatusCodes.Status422UnprocessableEntity,
            },
            Title = error.Message,
        };
        problem.Extensions["code"] = error.Code;
        if (details is { Count: > 0 })
        {
            problem.Extensions["details"] = details;
        }

        return problem;
    }

    private static ValidationProblemDetails FromValidation(ValidationException exception)
    {
        var errors = exception.Errors
            .GroupBy(e => ToCamelPath(e.PropertyName))
            .ToDictionary(g => g.Key, g => g.Select(e => e.ErrorCode).Distinct().ToArray());
        var problem = new ValidationProblemDetails(errors)
        {
            Status = StatusCodes.Status400BadRequest,
            Title = "One or more validation errors occurred.",
        };
        problem.Extensions["code"] = "validation.failed";
        return problem;
    }

    private static string ToCamelPath(string path) =>
        string.Join('.', path.Split('.').Select(p => p.Length == 0 ? p : char.ToLowerInvariant(p[0]) + p[1..]));
}

/// <summary>Validates the endpoint argument of type <typeparamref name="T"/> with FluentValidation.</summary>
public sealed class ValidationFilter<T> : IEndpointFilter where T : class
{
    public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        var validator = context.HttpContext.RequestServices.GetService(typeof(IValidator<T>)) as IValidator<T>;
        var argument = context.Arguments.OfType<T>().FirstOrDefault();
        if (validator is not null && argument is not null)
        {
            await validator.ValidateAndThrowAsync(argument, context.HttpContext.RequestAborted);
        }

        return await next(context);
    }
}

public static class ValidationEndpointExtensions
{
    public static RouteHandlerBuilder Validate<T>(this RouteHandlerBuilder builder) where T : class =>
        builder.AddEndpointFilter<ValidationFilter<T>>();
}
