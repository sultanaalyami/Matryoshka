using Gateway.Shared.Models;
using Gateway.Shared.Constants;
using System.Net.Http.Json;
using System.Text.Json;

namespace WasmMvcRuntime.Client.Services.Gateway;

/// <summary>
/// Gateway Client Interface - للتواصل مع Gateway API
/// </summary>
public interface IGatewayClient
{
    /// <summary>إرسال طلب عبر Gateway</summary>
    Task<GatewayResponse> SendAsync(GatewayRequest request, CancellationToken cancellationToken = default);
    
    /// <summary>GET request عبر Gateway</summary>
    Task<GatewayResponse> GetAsync(string endpoint, Dictionary<string, string>? queryParams = null);
    
    /// <summary>POST request عبر Gateway</summary>
    Task<GatewayResponse> PostAsync(string endpoint, object? body = null);
    
    /// <summary>PUT request عبر Gateway</summary>
    Task<GatewayResponse> PutAsync(string endpoint, object? body = null);
    
    /// <summary>DELETE request عبر Gateway</summary>
    Task<GatewayResponse> DeleteAsync(string endpoint);
    
    /// <summary>الحصول على Health Status</summary>
    Task<HealthCheckResult?> GetHealthAsync();
    
    /// <summary>الحصول على Metrics</summary>
    Task<GatewayMetrics?> GetMetricsAsync();
}

/// <summary>
/// Health Check Result من Gateway
/// </summary>
public sealed class HealthCheckResult
{
    public string Status { get; set; } = string.Empty;
    public DateTime Timestamp { get; set; }
    public TimeSpan Uptime { get; set; }
    public GatewayMetrics? Metrics { get; set; }
}

/// <summary>
/// Gateway Metrics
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
