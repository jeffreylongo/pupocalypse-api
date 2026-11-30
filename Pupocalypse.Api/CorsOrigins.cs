
using Microsoft.AspNetCore.Cors.Infrastructure;

namespace Pupocalypse.Api;

public static class CorsOrigins
{
    public const string PolicyName = "Pupocalypse";

    public static bool IsAllowed(string origin)
    {
        if (!Uri.TryCreate(origin, UriKind.Absolute, out var uri))
        {
            return false;
        }

        if (uri.Scheme is not ("http" or "https"))
        {
            return false;
        }

        var host = uri.Host;
        if (host is "pupocalypse.org" or "www.pupocalypse.org" or "jeffreylongo.github.io")
        {
            return uri.Scheme == "https";
        }

        // Local development and GitHub Pages project previews served via localhost.
        return host is "localhost" or "127.0.0.1" or "::1";
    }

    public static void Configure(CorsOptions options)
    {
        options.AddPolicy(PolicyName, policy =>
        {
            policy.SetIsOriginAllowed(IsAllowed)
                .AllowAnyHeader()
                .AllowAnyMethod();
        });
    }
}
