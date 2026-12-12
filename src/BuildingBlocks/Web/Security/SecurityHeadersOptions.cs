namespace Web.Security;
public sealed class SecurityHeadersOptions
{
    /// <summary>Enables or disables the security headers middleware entirely.</summary>
    public bool Enabled { get; set; } = true;

    /// <summary>Paths that manage their own CSP (e.g., OpenAPI/Scalar UI). CSP is skipped for them.</summary>
    public string[] ExcludedPaths { get; set; } = ["/scalar", "/openapi"];

    /// <summary>JSON API paths. They get the strictest CSP (nothing may load or embed).</summary>
    public string[] ApiPaths { get; set; } = ["/api"];

    /// <summary>Paths whose responses carry session data and must never be cached.</summary>
    public string[] NoStorePaths { get; set; } = ["/api/v1/identity"];

    /// <summary>Allow inline styles in the CSP used for non-API paths (e.g. an SPA in wwwroot).</summary>
    public bool AllowInlineStyles { get; set; } = true;

    /// <summary>Additional script sources appended to the non-API CSP.</summary>
    public string[] ScriptSources { get; set; } = [];

    /// <summary>Additional style sources appended to the non-API CSP.</summary>
    public string[] StyleSources { get; set; } = [];

    /// <summary>Additional connect sources (e.g. the API origin when the SPA is on another host).</summary>
    public string[] ConnectSources { get; set; } = [];
}