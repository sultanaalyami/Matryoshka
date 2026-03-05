namespace Gateway.Shared.Models;

/// <summary>
/// Gateway Response Model - استجابة موحدة من Gateway
/// </summary>
public sealed class GatewayResponse
{
    /// <summary>معرف الطلب الأصلي</summary>
    public string RequestId { get; set; } = string.Empty;
    
    /// <summary>هل النتيجة ناجحة</summary>
    public bool Success { get; set; }
    
    /// <summary>HTTP Status Code</summary>
    public int StatusCode { get; set; }
    
    /// <summary>Response Body (JSON)</summary>
    public string? Data { get; set; }
    
    /// <summary>Response Headers</summary>
    public Dictionary<string, string> Headers { get; set; } = new();
    
    /// <summary>رسالة خطأ (إن وجدت)</summary>
    public string? ErrorMessage { get; set; }
    
    /// <summary>تفاصيل الخطأ</summary>
    public string? ErrorDetails { get; set; }
    
    /// <summary>Timestamp</summary>
    public DateTime Timestamp { get; set; } = DateTime.UtcNow;
    
    /// <summary>وقت المعالجة (ms)</summary>
    public long ProcessingTimeMs { get; set; }
    
    /// <summary>هل من Cache</summary>
    public bool FromCache { get; set; }
    
    /// <summary>معلومات Gateway</summary>
    public GatewayInfo? GatewayInfo { get; set; }
    
    /// <summary>إنشاء استجابة ناجحة</summary>
    public static GatewayResponse Ok(string requestId, string? data = null)
    {
        return new GatewayResponse
        {
            RequestId = requestId,
            Success = true,
            StatusCode = 200,
            Data = data
        };
    }
    
    /// <summary>إنشاء استجابة خطأ</summary>
    public static GatewayResponse Error(string requestId, int statusCode, string errorMessage)
    {
        return new GatewayResponse
        {
            RequestId = requestId,
            Success = false,
            StatusCode = statusCode,
            ErrorMessage = errorMessage
        };
    }
}

/// <summary>
/// معلومات Gateway
/// </summary>
public sealed class GatewayInfo
{
    public string Version { get; set; } = "1.0.0";
    public string InstanceId { get; set; } = Environment.MachineName;
    public string Region { get; set; } = "Default";
}
