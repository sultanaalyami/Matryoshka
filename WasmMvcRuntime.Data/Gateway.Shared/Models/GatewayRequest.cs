namespace Gateway.Shared.Models;

/// <summary>
/// Gateway Request Model - يمثل طلب موحد من العميل
/// </summary>
public sealed class GatewayRequest
{
    /// <summary>معرف فريد للطلب</summary>
    public string RequestId { get; set; } = Guid.NewGuid().ToString();
    
    /// <summary>المستخدم الذي يرسل الطلب</summary>
    public string? UserId { get; set; }
    
    /// <summary>الـ endpoint المطلوب (مثل: /api/data/users)</summary>
    public string Endpoint { get; set; } = string.Empty;
    
    /// <summary>HTTP Method</summary>
    public string Method { get; set; } = "GET";
    
    /// <summary>Request Headers</summary>
    public Dictionary<string, string> Headers { get; set; } = new();
    
    /// <summary>Request Body (JSON)</summary>
    public string? Body { get; set; }
    
    /// <summary>Query Parameters</summary>
    public Dictionary<string, string> QueryParams { get; set; } = new();
    
    /// <summary>Timestamp</summary>
    public DateTime Timestamp { get; set; } = DateTime.UtcNow;
    
    /// <summary>Client Info (Browser, OS, etc.)</summary>
    public ClientInfo? ClientInfo { get; set; }
    
    /// <summary>هل يجب cache النتيجة</summary>
    public bool EnableCache { get; set; } = true;
    
    /// <summary>Cache TTL (seconds)</summary>
    public int CacheTtl { get; set; } = 300;
    
    /// <summary>مفتاح Cache (يُحسب تلقائياً)</summary>
    public string CacheKey => $"{Method}:{Endpoint}:{string.Join("&", QueryParams.Select(kv => $"{kv.Key}={kv.Value}"))}";
}

/// <summary>
/// معلومات العميل
/// </summary>
public sealed class ClientInfo
{
    public string UserAgent { get; set; } = string.Empty;
    public string IpAddress { get; set; } = string.Empty;
    public string DeviceType { get; set; } = "Unknown";
    public string Browser { get; set; } = "Unknown";
    public string OS { get; set; } = "Unknown";
}
