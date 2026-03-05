using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;

namespace Cepha.IdentityServer.Middleware;

/// <summary>
/// Financial-grade HTTP security headers per OWASP Secure Headers Project.
/// HSTS, CSP, X-Frame-Options, X-Content-Type-Options, Referrer-Policy, Permissions-Policy.
/// </summary>
public static class SecurityHeadersExtensions
{
    /// <summary>
    /// Adds security headers to all responses.
    /// Call before UseRouting() in the middleware pipeline.
    /// </summary>
    public static IApplicationBuilder UseCephaSecurityHeaders(this IApplicationBuilder app)
    {
        return app.Use(async (context, next) =>
        {
            var headers = context.Response.Headers;

            // Prevent clickjacking
            headers["X-Frame-Options"] = "DENY";

            // Prevent MIME sniffing
            headers["X-Content-Type-Options"] = "nosniff";

            // XSS protection (legacy, but still useful for older browsers)
            headers["X-XSS-Protection"] = "1; mode=block";

            // Strict Transport Security (1 year, include subdomains, preload-ready)
            headers["Strict-Transport-Security"] = "max-age=31536000; includeSubDomains; preload";

            // Content Security Policy — strict for API server
            headers["Content-Security-Policy"] = "default-src 'none'; frame-ancestors 'none'";

            // Referrer Policy — don't leak URLs
            headers["Referrer-Policy"] = "no-referrer";

            // Permissions Policy — deny all browser features (API server)
            headers["Permissions-Policy"] = "camera=(), microphone=(), geolocation=(), payment=()";

            // Cache control — no caching of auth responses
            headers["Cache-Control"] = "no-store, no-cache, must-revalidate, proxy-revalidate";
            headers["Pragma"] = "no-cache";

            // Prevent information leakage
            headers.Remove("Server");
            headers.Remove("X-Powered-By");

            await next();
        });
    }
}
