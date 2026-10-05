using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;

namespace FactoryMms.Api.Middleware;

/// <summary>
/// Phase 10 Part 1 — Security response headers.
/// Added to every HTTP response before anything else in the pipeline.
/// </summary>
public class SecurityHeadersMiddleware
{
    private readonly RequestDelegate _next;

    public SecurityHeadersMiddleware(RequestDelegate next)
    {
        _next = next;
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

        // Content-Security-Policy: this is a pure API — no scripts, no frames, no styles
        headers["Content-Security-Policy"] = "default-src 'none'; frame-ancestors 'none'";

        // HSTS: only send when the response is already being served over HTTPS.
        // Do NOT force HTTPS in the header itself — that is a server/reverse-proxy concern.
        if (context.Request.IsHttps)
        {
            headers["Strict-Transport-Security"] = "max-age=31536000; includeSubDomains";
        }

        await _next(context);
    }
}
