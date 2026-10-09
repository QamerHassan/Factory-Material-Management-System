using System.Text.Json;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;

namespace FactoryMms.Api.Middleware;

public class PasswordChangeEnforcementMiddleware
{
    private readonly RequestDelegate _next;

    public PasswordChangeEnforcementMiddleware(RequestDelegate next)
    {
        _next = next;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        if (context.User?.Identity?.IsAuthenticated == true)
        {
            var isPasswordChangeOnly = context.User.HasClaim("password_change_only", "true");
            if (isPasswordChangeOnly)
            {
                var path = context.Request.Path.Value?.ToLowerInvariant() ?? "";
                bool isAllowed = path.EndsWith("/auth/change-password") ||
                                 path.EndsWith("/auth/logout") ||
                                 path.EndsWith("/auth/me");

                if (!isAllowed)
                {
                    context.Response.StatusCode = StatusCodes.Status403Forbidden;
                    context.Response.ContentType = "application/json";
                    var response = new
                    {
                        success = false,
                        error = "Password change required. You must change your default password before accessing other endpoints.",
                        requiresPasswordChange = true
                    };
                    await context.Response.WriteAsync(JsonSerializer.Serialize(response));
                    return;
                }
            }
        }

        await _next(context);
    }
}
