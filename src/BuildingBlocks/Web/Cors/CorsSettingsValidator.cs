using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace Web.Cors;

internal sealed class CorsSettingsValidator(IHostEnvironment env) : IValidateOptions<CorsSettings>
{
    public ValidateOptionsResult Validate(string? name, CorsSettings s)
    {
        // Runs at startup via ValidateOnStart, so a bad config fails the boot, not the first request.
        if (s.AllowAll && !env.IsDevelopment())
            return ValidateOptionsResult.Fail(
                "CorsSettings.AllowAll is only permitted in Development when cookie authentication is used.");

        return ValidateOptionsResult.Success;
    }
}