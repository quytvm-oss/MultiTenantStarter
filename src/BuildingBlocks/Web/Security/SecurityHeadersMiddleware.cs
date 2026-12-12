using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Options;

namespace Web.Security;

public sealed class SecurityHeadersMiddleware
{
    private const string ApiCsp =
        "default-src 'none'; frame-ancestors 'none'; base-uri 'none'; form-action 'none'";

    private readonly RequestDelegate _next;
    private readonly SecurityHeadersOptions _options;
    private readonly string _pageCsp;

    public SecurityHeadersMiddleware(RequestDelegate next, IOptions<SecurityHeadersOptions> options)
    {
        _next = next;
        _options = options.Value;

        var script = string.Join(' ', _options.ScriptSources ?? []);
        var style = string.Join(' ', _options.StyleSources ?? []);
        var connect = string.Join(' ', _options.ConnectSources ?? []);

        // Built once: it only depends on configuration.
        _pageCsp =
            "default-src 'self'; " +
            "img-src 'self' data: https:; " +
            $"script-src 'self' {script}; " +
            $"style-src 'self' {(_options.AllowInlineStyles ? "'unsafe-inline' " : "")}{style}; " +
            $"connect-src 'self' {connect}; " +
            "object-src 'none'; frame-ancestors 'none'; base-uri 'self'; form-action 'self'";
    }

    public Task InvokeAsync(HttpContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        if (!_options.Enabled)  return _next(context);

        var path = context.Request.Path;

        string? csp;
        if (Matches(path, _options.ExcludedPaths)) csp = null;          // Scalar/OpenAPI manage their own
        else if (Matches(path, _options.ApiPaths)) csp = ApiCsp;        // JSON API
        else csp = _pageCsp;                                            // SPA / static pages

        var noStore = Matches(path, _options.NoStorePaths);

        // OnStarting: applied when the response starts, so headers survive UseExceptionHandler
        // clearing the response (500s keep their security headers).
        context.Response.OnStarting(() =>
        {
            var headers = context.Response.Headers;

            headers["X-Content-Type-Options"] = "nosniff";
            headers["X-Frame-Options"] = "DENY";
            headers["Referrer-Policy"] = "strict-origin-when-cross-origin";
            headers["X-XSS-Protection"] = "0";
            headers["Permissions-Policy"] = "camera=(), microphone=(), geolocation=()";

            // Needs UseForwardedHeaders when TLS terminates at a proxy, otherwise IsHttps is false.
            // Add "; includeSubDomains" only if every subdomain serves HTTPS.
            if (context.Request.IsHttps)
                headers["Strict-Transport-Security"] = "max-age=31536000";

            if (csp is not null && !headers.ContainsKey("Content-Security-Policy"))
                headers["Content-Security-Policy"] = csp;

            if (noStore && !headers.ContainsKey("Cache-Control"))
            {
                headers["Cache-Control"] = "no-store";
                headers["Pragma"] = "no-cache";
            }

            return Task.CompletedTask;
        });

        return _next(context);
    }

    private static bool Matches(PathString path, string[]? prefixes) =>
        prefixes?.Any(p => path.StartsWithSegments(p, StringComparison.OrdinalIgnoreCase)) == true;
}