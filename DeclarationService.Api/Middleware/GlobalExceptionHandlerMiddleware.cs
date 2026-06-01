using System.Net;
using System.Text.Json;
using DeclarationService.Domain.Exceptions;

namespace DeclarationService.Api.Middleware;

public class GlobalExceptionHandlerMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<GlobalExceptionHandlerMiddleware> _logger;

    public GlobalExceptionHandlerMiddleware(
        RequestDelegate next,
        ILogger<GlobalExceptionHandlerMiddleware> logger)
    {
        _next   = next;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await _next(context);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Unhandled exception on {Method} {Path}",
                context.Request.Method, context.Request.Path);
            await HandleExceptionAsync(context, ex);
        }
    }

    private static Task HandleExceptionAsync(HttpContext context, Exception exception)
    {
        var (code, message) = exception switch
        {
            NotFoundException =>
                (HttpStatusCode.NotFound, exception.Message),

            // Business-logic errors: message is intentionally user-facing.
            InvalidOperationException or ArgumentException =>
                (HttpStatusCode.BadRequest, exception.Message),

            UnauthorizedAccessException =>
                (HttpStatusCode.Forbidden, "Access denied."),

            // Never expose internal details for unexpected failures.
            _ =>
                (HttpStatusCode.InternalServerError,
                 "An internal server error occurred. Please try again later.")
        };

        var body = JsonSerializer.Serialize(new { error = message });
        context.Response.ContentType  = "application/json";
        context.Response.StatusCode   = (int)code;
        return context.Response.WriteAsync(body);
    }
}
