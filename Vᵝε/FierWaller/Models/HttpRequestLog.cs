namespace FierWaller.Models;

/// <summary>
/// نموذج لتخزين بيانات طلبات HTTP المُلتقطة
/// </summary>
public class HttpRequestLog
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public DateTime Timestamp { get; set; } = DateTime.Now;
    public string Method { get; set; } = string.Empty;
    public string Url { get; set; } = string.Empty;
    public string Host { get; set; } = string.Empty;
    public int StatusCode { get; set; }
    public string StatusDescription { get; set; } = string.Empty;
    public Dictionary<string, string> RequestHeaders { get; set; } = new();
    public Dictionary<string, string> ResponseHeaders { get; set; } = new();
    public string RequestBody { get; set; } = string.Empty;
    public string ResponseBody { get; set; } = string.Empty;
    public string ContentType { get; set; } = string.Empty;
    public long RequestSize { get; set; }
    public long ResponseSize { get; set; }
    public double Duration { get; set; }
    public bool IsHttps { get; set; }
    public string Protocol { get; set; } = string.Empty;

    /// <summary>
    /// تحويل الرؤوس إلى نص مُنسق
    /// </summary>
    public string GetRequestHeadersFormatted()
    {
        return string.Join("\n", RequestHeaders.Select(h => $"{h.Key}: {h.Value}"));
    }

    public string GetResponseHeadersFormatted()
    {
        return string.Join("\n", ResponseHeaders.Select(h => $"{h.Key}: {h.Value}"));
    }

    /// <summary>
    /// الحصول على لون حسب رمز الحالة
    /// </summary>
    public string GetStatusColor()
    {
        return StatusCode switch
        {
            >= 200 and < 300 => "success",
            >= 300 and < 400 => "info",
            >= 400 and < 500 => "warning",
            >= 500 => "danger",
            _ => "secondary"
        };
    }

    /// <summary>
    /// الحصول على لون حسب نوع الطلب
    /// </summary>
    public string GetMethodColor()
    {
        return Method.ToUpper() switch
        {
            "GET" => "primary",
            "POST" => "success",
            "PUT" => "warning",
            "DELETE" => "danger",
            "PATCH" => "info",
            "OPTIONS" => "secondary",
            "HEAD" => "dark",
            _ => "light"
        };
    }
}

/// <summary>
/// إحصائيات المرور
/// </summary>
public class TrafficStatistics
{
    public int TotalRequests { get; set; }
    public int SuccessfulRequests { get; set; }
    public int FailedRequests { get; set; }
    public long TotalDataTransferred { get; set; }
    public double AverageResponseTime { get; set; }
    public Dictionary<string, int> RequestsByMethod { get; set; } = new();
    public Dictionary<string, int> RequestsByHost { get; set; } = new();
    public Dictionary<int, int> RequestsByStatusCode { get; set; } = new();
}

/// <summary>
/// إعدادات المراقبة
/// </summary>
public class MonitorSettings
{
    public List<string> AllowedDomains { get; set; } = new()
    {
        "github.com",
        "api.github.com",
        "github.dev",
        "windows.net",
        "visualstudio.com",
        "microsoft.com"
    };
    public int ProxyPort { get; set; } = 8888;
    public bool CaptureRequestBody { get; set; } = true;
    public bool CaptureResponseBody { get; set; } = true;
    public bool DecryptHttps { get; set; } = true;
    public int MaxBodySize { get; set; } = 1024 * 1024; // 1 MB
    public int MaxLogsCount { get; set; } = 1000;
}
