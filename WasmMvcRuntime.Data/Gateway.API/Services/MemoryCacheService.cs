using Microsoft.Extensions.Caching.Memory;
using System.Text.Json;

namespace Gateway.API.Services;

/// <summary>
/// In-Memory Cache Service (للتطوير)
/// في الإنتاج: استخدم Redis (RedisCacheService)
/// </summary>
public sealed class MemoryCacheService : ICacheService
{
    private readonly IMemoryCache _cache;
    private readonly ILogger<MemoryCacheService> _logger;

    public MemoryCacheService(
        IMemoryCache cache,
        ILogger<MemoryCacheService> logger)
    {
        _cache = cache;
        _logger = logger;
    }

    public Task<T?> GetAsync<T>(string key) where T : class
    {
        if (_cache.TryGetValue(key, out T? value))
        {
            _logger.LogTrace("Cache hit: {Key}", key);
            return Task.FromResult(value);
        }

        _logger.LogTrace("Cache miss: {Key}", key);
        return Task.FromResult<T?>(null);
    }

    public Task SetAsync<T>(string key, T value, TimeSpan? expiration = null) where T : class
    {
        var options = new MemoryCacheEntryOptions();
        
        if (expiration.HasValue)
        {
            options.SetAbsoluteExpiration(expiration.Value);
        }
        else
        {
            options.SetSlidingExpiration(TimeSpan.FromMinutes(5));
        }

        _cache.Set(key, value, options);
        
        _logger.LogTrace("Cache set: {Key} (expiration: {Expiration})", key, expiration);
        
        return Task.CompletedTask;
    }

    public Task RemoveAsync(string key)
    {
        _cache.Remove(key);
        _logger.LogTrace("Cache removed: {Key}", key);
        return Task.CompletedTask;
    }

    public Task<bool> ExistsAsync(string key)
    {
        var exists = _cache.TryGetValue(key, out _);
        return Task.FromResult(exists);
    }

    public Task ClearAsync()
    {
        // MemoryCache doesn't have a Clear method
        // You would need to track keys separately or recreate the cache
        _logger.LogWarning("Clear operation not fully supported in MemoryCache");
        return Task.CompletedTask;
    }
}
