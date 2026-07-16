using System.Diagnostics;
using System.Globalization;
using System.Text.Json;
using GlobalDiagnosticsApi.Exceptions;
using Microsoft.AspNetCore.Mvc;

namespace GlobalDiagnosticsApi.Middleware;

/// <summary>Records request duration and converts application exceptions to ProblemDetails responses.</summary>
public sealed class DiagnosticMiddleware(
    RequestDelegate next,
    ILogger<DiagnosticMiddleware> logger,
    IHostEnvironment environment)
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public async Task InvokeAsync(HttpContext context)
    {
        var startedAt = Stopwatch.GetTimestamp();

        try
        {
            await next(context);
        }
        catch (Exception exception)
        {
            await WriteProblemAsync(context, exception);
        }
        LogRequestCompletion(context, Stopwatch.GetElapsedTime(startedAt));
    }

    private async Task WriteProblemAsync(HttpContext context, Exception exception)
    {
        if (context.Response.HasStarted)
        {
            logger.LogError(exception, "Unhandled exception occurred after the response started.");
            return;
        }

        var (statusCode, title) = exception switch
        {
            DemoValidationException => (StatusCodes.Status400BadRequest, "Validation failed"),
            DemoNotFoundException => (StatusCodes.Status404NotFound, "Resource not found"),
            _ => (StatusCodes.Status500InternalServerError, "An unexpected error occurred")
        };

        logger.LogError(exception, "Request {Method} {Path} failed with status {StatusCode}",
            context.Request.Method, context.Request.Path, statusCode);

        var problem = new ProblemDetails
        {
            Status = statusCode,
            Title = title,
            Detail = statusCode == StatusCodes.Status500InternalServerError && !environment.IsDevelopment()
                ? "Contact support with the trace identifier."
                : exception.Message,
            Instance = context.Request.Path
        };
        problem.Extensions["traceId"] = context.TraceIdentifier;

        context.Response.Clear();
        context.Response.StatusCode = statusCode;
        context.Response.ContentType = "application/problem+json";
        await JsonSerializer.SerializeAsync(context.Response.Body, problem, JsonOptions);
    }

    private void LogRequestCompletion(HttpContext context, TimeSpan elapsed)
    {
        // Format directly into stack memory, avoiding a temporary formatted string.
        Span<char> milliseconds = stackalloc char[32];
        elapsed.TotalMilliseconds.TryFormat(
            milliseconds, out var written, "F2", CultureInfo.InvariantCulture);

        logger.LogInformation(
            "{Method} {Path} completed with {StatusCode} in {ElapsedMilliseconds} ms",
            context.Request.Method,
            context.Request.Path,
            context.Response.StatusCode,
            milliseconds[..written].ToString());
    }
}
