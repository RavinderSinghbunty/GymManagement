using GymManagement.Application.Attendance;
using GymManagement.Application.Common;
using Microsoft.AspNetCore.Mvc;

namespace GymManagement.API.Middleware;

public sealed class ExceptionHandlingMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<ExceptionHandlingMiddleware> _logger;

    public ExceptionHandlingMiddleware(RequestDelegate next, ILogger<ExceptionHandlingMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await _next(context);
        }
        catch (Exception exception)
        {
            await WriteProblemAsync(context, exception);
        }
    }

    private async Task WriteProblemAsync(HttpContext context, Exception exception)
    {
        if (context.Response.HasStarted)
        {
            throw exception;
        }

        var (status, title, errors) = exception switch
        {
            AppValidationException validation => (StatusCodes.Status400BadRequest, validation.Message, validation.Errors),
            UnauthorizedAppException unauthorized => (StatusCodes.Status401Unauthorized, unauthorized.Message, null),
            NotFoundException notFound => (StatusCodes.Status404NotFound, notFound.Message, null),
            ConflictException conflict => (StatusCodes.Status409Conflict, conflict.Message, null),
            KioskCheckInRejectedException rejected => (StatusCodes.Status422UnprocessableEntity, rejected.Message, null),
            _ => (StatusCodes.Status500InternalServerError, "An unexpected error occurred.", null)
        };

        if (status == StatusCodes.Status500InternalServerError)
        {
            _logger.LogError(exception, "Unhandled exception while processing {Method} {Path}", context.Request.Method, context.Request.Path);
        }
        else
        {
            _logger.LogWarning(exception, "Request failed with {StatusCode} for {Method} {Path}", status, context.Request.Method, context.Request.Path);
        }

        context.Response.Clear();
        context.Response.StatusCode = status;
        context.Response.ContentType = "application/problem+json";

        if (errors is { Count: > 0 })
        {
            var validationProblem = new ValidationProblemDetails(errors.ToDictionary(pair => pair.Key, pair => pair.Value))
            {
                Status = status,
                Title = title,
                Instance = context.Request.Path
            };
            await context.Response.WriteAsJsonAsync(validationProblem);
            return;
        }

        var problem = new ProblemDetails
        {
            Status = status,
            Title = title,
            Instance = context.Request.Path
        };
        if (exception is KioskCheckInRejectedException { Reason: var reason })
        {
            problem.Extensions["code"] = reason.ToString();
        }

        await context.Response.WriteAsJsonAsync(problem);
    }
}
