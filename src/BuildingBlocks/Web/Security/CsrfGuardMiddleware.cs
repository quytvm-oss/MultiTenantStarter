using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Options;

using Web.Cors;

namespace Web.Security;

/// <summary>
/// Defense in depth next to SameSite=Lax: unsafe requests carrying auth cookies must come from an
/// allowed origin AND carry a custom header (which cross-site pages cannot send without a CORS preflight).
/// Must run after UseForwardedHeaders and UseCors.
/// </summary>
public sealed class CsrfGuardMiddleware(RequestDelegate next, IOptions<CorsSettings> cors)
{
    private const string CsrfHeader = "X-Requested-With";

    private readonly HashSet<string> _origins = new(
        (cors.Value.AllowedOrigins ?? []).Select(Normalize),
        StringComparer.OrdinalIgnoreCase);

    private readonly bool _allowAll = cors.Value.AllowAll;

    public async Task InvokeAsync(HttpContext ctx)
    {
        var method = ctx.Request.Method;
        var isUnsafe = !(HttpMethods.IsGet(method) || HttpMethods.IsHead(method) || HttpMethods.IsOptions(method));
        var hasAuthCookie = ctx.Request.Cookies.ContainsKey("access_token")
                            || ctx.Request.Cookies.ContainsKey("refresh_token");

        if (!isUnsafe || !hasAuthCookie)
        {
            await next(ctx);
            return;
        }

        var origin = Normalize(ctx.Request.Headers.Origin.ToString());
        var selfOrigin = $"{ctx.Request.Scheme}://{ctx.Request.Host}";

        // An empty Origin is acceptable only because the custom header check below still applies.
        // The literal "null" origin (sandboxed iframes) is not in the set, so it is rejected.
        var originOk = origin.Length == 0
                       || _allowAll
                       || string.Equals(origin, selfOrigin, StringComparison.OrdinalIgnoreCase)
                       || _origins.Contains(origin);

        var headerOk = ctx.Request.Headers.ContainsKey(CsrfHeader);

        if (originOk && headerOk)
        {
            await next(ctx);
            return;
        }

        ctx.Response.StatusCode = StatusCodes.Status403Forbidden;
        await ctx.Response.WriteAsJsonAsync(new
        {
            errorType = "CSRF_BLOCKED",
            errorMessage = !originOk ? "Origin not allowed" : $"Missing {CsrfHeader}"
        });
    }

    private static string Normalize(string? origin) => (origin ?? string.Empty).Trim().TrimEnd('/');
}