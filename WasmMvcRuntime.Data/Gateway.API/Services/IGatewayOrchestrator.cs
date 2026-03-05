using Gateway.Shared.Models;

namespace Gateway.API.Services;

/// <summary>
/// Gateway Orchestrator - المنسق الرئيسي للـ Gateway
/// </summary>
public interface IGatewayOrchestrator
{
    /// <summary>معالجة طلب Gateway</summary>
    Task<GatewayResponse> ProcessRequestAsync(GatewayRequest request, CancellationToken cancellationToken = default);
    
    /// <summary>الحصول على إحصائيات Gateway</summary>
    Task<GatewayMetrics> GetMetricsAsync();
}

/// <summary>
/// إحصائيات Gateway
/// </summary>
public sealed class GatewayMetrics
{
    public long TotalRequests { get; set; }
    public long SuccessfulRequests { get; set; }
    public long FailedRequests { get; set; }
    public long CachedResponses { get; set; }
    public double AverageResponseTimeMs { get; set; }
    public int ActiveSseConnections { get; set; }
    public DateTime StartTime { get; set; }
    public TimeSpan Uptime => DateTime.UtcNow - StartTime;
}
