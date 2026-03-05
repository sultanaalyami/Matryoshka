using Gateway.Shared.Models;
using System.Diagnostics;
using System.Text.Json;

namespace Gateway.API.Services;

/// <summary>
/// Gateway Orchestrator Implementation
/// </summary>
public sealed class GatewayOrchestrator : IGatewayOrchestrator
{
    private readonly IBackendProxyService _backendProxy;
    private readonly ICacheService _cache;
    private readonly ILogger<GatewayOrchestrator> _logger;
    
    private long _totalRequests = 0;
    private long _successfulRequests = 0;
    private long _failedRequests = 0;
    private long _cachedResponses = 0;
    private readonly List<long> _responseTimes = new();
    private readonly object _metricsLock = new();
    private readonly DateTime _startTime = DateTime.UtcNow;

    public GatewayOrchestrator(
        IBackendProxyService backendProxy,
        ICacheService cache,
        ILogger<GatewayOrchestrator> logger)
    {
        _backendProxy = backendProxy;
        _cache = cache;
        _logger = logger;
    }

    public async Task<GatewayResponse> ProcessRequestAsync(
        GatewayRequest request, 
        CancellationToken cancellationToken = default)
    {
        var sw = Stopwatch.StartNew();
        
        try
        {
            Interlocked.Increment(ref _totalRequests);
            
            _logger.LogInformation(
                "Processing request {RequestId}: {Method} {Endpoint}",
                request.RequestId, request.Method, request.Endpoint);

            // 1️⃣ Check Cache (إذا كان enabled)
            if (request.EnableCache && string.Equals(request.Method, "GET", StringComparison.OrdinalIgnoreCase))
            {
                var cachedResponse = await _cache.GetAsync<GatewayResponse>(request.CacheKey);
                if (cachedResponse != null)
                {
                    _logger.LogInformation("Cache hit for {RequestId}", request.RequestId);
                    Interlocked.Increment(ref _cachedResponses);
                    
                    cachedResponse.FromCache = true;
                    cachedResponse.ProcessingTimeMs = sw.ElapsedMilliseconds;
                    
                    RecordMetrics(sw.ElapsedMilliseconds, true);
                    return cachedResponse;
                }
            }

            // 2️⃣ Forward to Backend
            var response = await _backendProxy.ForwardRequestAsync(request, cancellationToken);
            
            // 3️⃣ Cache Response (إذا كان ناجح و cacheable)
            if (response.Success && request.EnableCache && string.Equals(request.Method, "GET", StringComparison.OrdinalIgnoreCase))
            {
                await _cache.SetAsync(
                    request.CacheKey, 
                    response, 
                    TimeSpan.FromSeconds(request.CacheTtl));
            }

            // 4️⃣ Update Metrics
            sw.Stop();
            response.ProcessingTimeMs = sw.ElapsedMilliseconds;
            
            if (response.Success)
            {
                Interlocked.Increment(ref _successfulRequests);
            }
            else
            {
                Interlocked.Increment(ref _failedRequests);
            }
            
            RecordMetrics(sw.ElapsedMilliseconds, response.Success);
            
            _logger.LogInformation(
                "Completed request {RequestId} in {ElapsedMs}ms: {StatusCode}",
                request.RequestId, sw.ElapsedMilliseconds, response.StatusCode);

            return response;
        }
        catch (Exception ex)
        {
            sw.Stop();
            Interlocked.Increment(ref _failedRequests);
            RecordMetrics(sw.ElapsedMilliseconds, false);
            
            _logger.LogError(ex, "Error processing request {RequestId}", request.RequestId);
            
            var errorResponse = GatewayResponse.Error(
                request.RequestId,
                500,
                "Internal server error occurred"
            );
            errorResponse.ErrorDetails = ex.Message;
            errorResponse.ProcessingTimeMs = sw.ElapsedMilliseconds;
            
            return errorResponse;
        }
    }

    public Task<GatewayMetrics> GetMetricsAsync()
    {
        lock (_metricsLock)
        {
            var avgResponseTime = _responseTimes.Count > 0 
                ? _responseTimes.Average() 
                : 0;

            return Task.FromResult(new GatewayMetrics
            {
                TotalRequests = _totalRequests,
                SuccessfulRequests = _successfulRequests,
                FailedRequests = _failedRequests,
                CachedResponses = _cachedResponses,
                AverageResponseTimeMs = avgResponseTime,
                StartTime = _startTime
            });
        }
    }

    private void RecordMetrics(long responseTimeMs, bool success)
    {
        lock (_metricsLock)
        {
            _responseTimes.Add(responseTimeMs);
            
            // Keep only last 1000 measurements
            if (_responseTimes.Count > 1000)
            {
                _responseTimes.RemoveAt(0);
            }
        }
    }
}
