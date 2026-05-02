using System.Net;
using System.Text.Json;

namespace DeclarationService.Api.Middleware;

public class GlobalExceptionHandlerMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<GlobalExceptionHandlerMiddleware> _logger;

    public GlobalExceptionHandlerMiddleware(
        RequestDelegate next,
        ILogger<GlobalExceptionHandlerMiddleware> logger)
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
        catch (Exception ex)
        {
            _logger.LogError(ex, "Unhandled exception on {Method} {Path}",
                context.Request.Method, context.Request.Path);
            await HandleExceptionAsync(context, ex);
        }
    }

    private static Task HandleExceptionAsync(HttpContext context, Exception exception)
    {
        HttpStatusCode code;
        string userMessage;

        switch (exception)
        {
            case InvalidOperationException:
                code = HttpStatusCode.BadRequest;
                // Business-logic messages are intentionally user-facing.
                userMessage = exception.Message;
                break;
            case ArgumentException:
                code = HttpStatusCode.BadRequest;
                userMessage = exception.Message;
                break;
            case UnauthorizedAccessException:
                code = HttpStatusCode.Forbidden;
                userMessage = "Доступ заборонено";
                break;
            default:
                // Never expose internal details for unexpected failures.
                code = HttpStatusCode.InternalServerError;
                userMessage = "Виникла внутрішня помилка сервера. Будь ласка, спробуйте пізніше.";
                break;
        }

        var result = JsonSerializer.Serialize(new { error = userMessage });
        context.Response.ContentType = "application/json";
        context.Response.StatusCode = (int)code;
        return context.Response.WriteAsync(result);
    }
}

