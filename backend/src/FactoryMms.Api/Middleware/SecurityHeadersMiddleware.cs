using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Hosting;

namespace FactoryMms.Api.Middleware;

/// <summary>
/// Phase 10 Part 1 — Security response headers.
/// Added to every HTTP response before anything else in the pipeline.
/// </summary>
public class SecurityHeadersMiddleware
{
    private readonly RequestDelegate _next;
    private readonly IWebHostEnvironment _env;

    public SecurityHeadersMiddleware(RequestDelegate next, IWebHostEnvironment env)
    {
        _next = next;
        _env = env;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        var headers = context.Response.Headers;

        // Prevent MIME-type sniffing
        headers["X-Content-Type-Options"] = "nosniff";

        // Block clickjacking — this API is called from a known frontend, never framed
        headers["X-Frame-Options"] = "DENY";

        // Disable legacy XSS filter (modern browsers ignore it; it can itself be exploited)
        headers["X-XSS-Protection"] = "0";

        // Do not leak the referrer URL to third-party destinations
        headers["Referrer-Policy"] = "strict-origin-when-cross-origin";

        // Restrict browser features not needed by a JSON API
        headers["Permissions-Policy"] = "camera=(), microphone=(), geolocation=(), payment=()";

        // In non-Production environments, skip the strict CSP on Swagger routes so that
        // Swagger UI can load its bundled scripts and stylesheets without being blocked.
        var isSwaggerPath = context.Request.Path.StartsWithSegments("/swagger");
        if (!_env.IsProduction() && isSwaggerPath)
        {
            // Permissive CSP for Swagger UI only in dev/staging
            headers["Content-Security-Policy"] =
                "default-src 'self'; script-src 'self' 'unsafe-inline'; style-src 'self' 'unsafe-inline'; img-src 'self' data:; frame-ancestors 'none'";
        }
        else
        {
            // Strict CSP for all API endpoints — no scripts, no frames, no styles
            headers["Content-Security-Policy"] = "default-src 'none'; frame-ancestors 'none'";
        }

        // HSTS: only send when the response is already being served over HTTPS.
        // Do NOT force HTTPS in the header itself — that is a server/reverse-proxy concern.
        if (context.Request.IsHttps)
        {
            headers["Strict-Transport-Security"] = "max-age=31536000; includeSubDomains";
        }

        await _next(context);
    }
}
