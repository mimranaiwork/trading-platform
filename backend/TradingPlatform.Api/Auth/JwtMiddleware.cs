namespace TradingPlatform.Api.Auth;

/// <summary>
/// Lightweight stand-in for [Authorize] + JwtBearer middleware. Validates
/// the Bearer token on routes under /api/portfolio and /api/orders, and
/// stores the resulting JwtPrincipal on HttpContext.Items["user"] for
/// controllers to read. Swap for the official JwtBearer handler once
/// NuGet packages are restored in a normal dev environment.
/// </summary>
public class JwtMiddleware
{
    private readonly RequestDelegate _next;
    private static readonly string[] ProtectedPrefixes = { "/api/portfolio", "/api/orders" };

    public JwtMiddleware(RequestDelegate next) => _next = next;

    public async Task InvokeAsync(HttpContext context, JwtTokenService jwt)
    {
        var path = context.Request.Path.Value ?? "";
        var requiresAuth = ProtectedPrefixes.Any(p => path.StartsWith(p, StringComparison.OrdinalIgnoreCase));

        if (requiresAuth)
        {
            var header = context.Request.Headers.Authorization.FirstOrDefault();
            var token = header?.StartsWith("Bearer ") == true ? header["Bearer ".Length..] : null;

            if (token is null || !jwt.TryValidate(token, out var principal))
            {
                context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                await context.Response.WriteAsJsonAsync(new { error = "Invalid or missing token" });
                return;
            }

            context.Items["user"] = principal;
        }

        await _next(context);
    }
}
