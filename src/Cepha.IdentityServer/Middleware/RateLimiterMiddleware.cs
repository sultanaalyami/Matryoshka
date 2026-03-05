using System.Collections.Concurrent;
using System.Net;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Cepha.IdentityServer.Configuration;

namespace Cepha.IdentityServer.Middleware;

/// <summary>
/// Adaptive IP-based rate limiter with separate limits for auth vs. discovery endpoints.
/// Returns 429 Too Many Requests with Retry-After header.
/// </summary>
public static class RateLimiterExtensions
{
    public static IApplicationBuilder UseCephaRateLimiter(this IApplicationBuilder app)
    {
        return app.UseMiddleware<AdaptiveRateLimiterMiddleware>();
    }
}

public sealed class AdaptiveRateLimiterMiddleware
{
    private readonly RequestDelegate _next;
    private readonly IdentityServerOptions _options;
    private readonly ConcurrentDictionary<string, RateBucket> _buckets = new();
    private DateTime _lastCleanup = DateTime.UtcNow;

    // Strict endpoints (authentication/token)
    private static readonly HashSet<string> StrictPaths = new(StringComparer.OrdinalIgnoreCase)
    {
        "/token", "/authorize", "/passkey/register", "/passkey/authenticate",
        "/2fa/verify", "/admin/clients", "/admin/pqc/keygen"
    };

    public AdaptiveRateLimiterMiddleware(RequestDelegate next, IdentityServerOptions options)
    {
        _next = next;
        _options = options;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        var ip = context.Connection.RemoteIpAddress?.ToString() ?? "unknown";
        var path = context.Request.Path.Value?.ToLowerInvariant() ?? "/";

        var isStrict = StrictPaths.Any(p => path.StartsWith(p));
        var limit = isStrict ? _options.LoginRateLimitPerMinute : _options.RateLimitPerMinute;

        var key = $"{ip}:{(isStrict ? "strict" : "general")}";
        var bucket = _buckets.GetOrAdd(key, _ => new RateBucket());

        if (!bucket.TryConsume(limit))
        {
            var retryAfter = 60 - (int)(DateTime.UtcNow - bucket.WindowStart).TotalSeconds;
            if (retryAfter <= 0) retryAfter = 60;

            context.Response.StatusCode = (int)HttpStatusCode.TooManyRequests;
            context.Response.Headers["Retry-After"] = retryAfter.ToString();
            context.Response.Headers["X-RateLimit-Limit"] = limit.ToString();
            context.Response.Headers["X-RateLimit-Remaining"] = "0";

            await context.Response.WriteAsJsonAsync(new
            {
                error = "rate_limit_exceeded",
                error_description = $"Too many requests. Limit: {limit}/min. Retry after {retryAfter}s.",
                retry_after = retryAfter
            });
            return;
        }

        // Add rate limit headers to successful responses
        context.Response.OnStarting(() =>
        {
            context.Response.Headers["X-RateLimit-Limit"] = limit.ToString();
            context.Response.Headers["X-RateLimit-Remaining"] = Math.Max(0, limit - bucket.Count).ToString();
            return Task.CompletedTask;
        });

        // Periodic cleanup
        if ((DateTime.UtcNow - _lastCleanup).TotalMinutes > 5)
        {
            _lastCleanup = DateTime.UtcNow;
            CleanupStale();
        }

        await _next(context);
    }

    private void CleanupStale()
    {
        var cutoff = DateTime.UtcNow.AddMinutes(-2);
        foreach (var kv in _buckets)
            if (kv.Value.WindowStart < cutoff)
                _buckets.TryRemove(kv.Key, out _);
    }

    private sealed class RateBucket
    {
        private int _count;
        public DateTime WindowStart { get; private set; } = DateTime.UtcNow;
        public int Count => _count;

        public bool TryConsume(int limit)
        {
            var now = DateTime.UtcNow;
            if ((now - WindowStart).TotalSeconds >= 60)
            {
                // Reset window
                WindowStart = now;
                Interlocked.Exchange(ref _count, 0);
            }

            return Interlocked.Increment(ref _count) <= limit;
        }
    }
}
