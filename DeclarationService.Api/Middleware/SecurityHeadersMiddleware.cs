namespace DeclarationService.Api.Middleware;

/// <summary>
/// Adds security-related HTTP response headers to every response.
/// </summary>
public class SecurityHeadersMiddleware
{
    private readonly RequestDelegate _next;
    private readonly bool _isDevelopment;

    public SecurityHeadersMiddleware(RequestDelegate next, IWebHostEnvironment env)
    {
        _next = next;
        _isDevelopment = env.IsDevelopment();
    }

    public async Task InvokeAsync(HttpContext context)
    {
        var headers = context.Response.Headers;

        // Prevent MIME-type sniffing
        headers["X-Content-Type-Options"] = "nosniff";

        // Prevent this API response from being embedded in a frame
        headers["X-Frame-Options"] = "DENY";

        // Limit referrer information sent with cross-origin requests
        headers["Referrer-Policy"] = "strict-origin-when-cross-origin";

        // Disable browser features not used by this API
        headers["Permissions-Policy"] = "camera=(), microphone=(), geolocation=(), payment=()";

        // Force HTTPS for one year in production (never set in HTTP-only dev)
        if (!_isDevelopment)
        {
            headers["Strict-Transport-Security"] = "max-age=31536000; includeSubDomains";
        }

        // Restrict what sources this API allows — no inline scripts, only self
        // This primarily protects the Swagger UI served from this origin in dev.
        headers["Content-Security-Policy"] = _isDevelopment
            ? "default-src 'self'; script-src 'self' 'unsafe-inline'; style-src 'self' 'unsafe-inline'; img-src 'self' data:; frame-ancestors 'none'"
            : "default-src 'none'; frame-ancestors 'none'";

        // Remove the Server header to avoid fingerprinting
        context.Response.Headers.Remove("Server");
        context.Response.Headers.Remove("X-Powered-By");

        await _next(context);
    }
}
