using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace SportsCenterManagement.Api.Middleware;

public sealed partial class ExceptionHandlingMiddleware(
    RequestDelegate next,
    ILogger<ExceptionHandlingMiddleware> logger)
{
    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await next(context);
        }
        catch (Exception exception)
        {
            LogUnhandledException(logger, exception, context.Request.Path);
            var concurrency = IsConcurrencyConflict(exception);
            var status = concurrency ? StatusCodes.Status409Conflict : StatusCodes.Status500InternalServerError;
            var problem = new ProblemDetails
            {
                Status = status,
                Title = concurrency ? "Concurrent update conflict." : "An unexpected error occurred.",
                Detail = concurrency ? "The resource changed concurrently. Reload it and retry the operation." : "The request could not be completed.",
                Instance = context.Request.Path,
            };
            problem.Extensions["traceId"] = context.TraceIdentifier;
            // Chapter 25.1: a server failure carries the INTERNAL_ERROR business code.
            problem.Extensions["code"] = concurrency ? "CONCURRENCY_CONFLICT" : "INTERNAL_ERROR";

            context.Response.Clear();
            context.Response.StatusCode = status;
            context.Response.ContentType = "application/problem+json";
            await context.Response.WriteAsJsonAsync(
                problem,
                options: null,
                contentType: "application/problem+json",
                cancellationToken: context.RequestAborted);
        }
    }

    private static bool IsConcurrencyConflict(Exception exception)
    {
        for (Exception? current = exception; current is not null; current = current.InnerException)
        {
            if (current is DbUpdateConcurrencyException or SqlException { Number: 1205 or 1222 })
                return true;
        }
        return false;
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Unhandled exception for {Path}")]
    private static partial void LogUnhandledException(ILogger logger, Exception exception, PathString path);
}
