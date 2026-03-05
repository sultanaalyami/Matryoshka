namespace Gateway.Shared.Models;

/// <summary>
/// SSE Message Model - رسالة عبر Server-Sent Events
/// </summary>
public sealed class SseMessage
{
    /// <summary>معرف فريد للرسالة</summary>
    public string MessageId { get; set; } = Guid.NewGuid().ToString();
    
    /// <summary>نوع الرسالة</summary>
    public MessageType Type { get; set; }
    
    /// <summary>نوع الحدث (event name في SSE)</summary>
    public string EventType { get; set; } = "message";
    
    /// <summary>البيانات (JSON)</summary>
    public string? Data { get; set; }
    
    /// <summary>Timestamp</summary>
    public DateTime Timestamp { get; set; } = DateTime.UtcNow;
    
    /// <summary>من (Server/Client)</summary>
    public string From { get; set; } = "Server";
    
    /// <summary>إلى (userId أو broadcast)</summary>
    public string? To { get; set; }
    
    /// <summary>Priority (1=Low, 5=High)</summary>
    public int Priority { get; set; } = 3;
    
    /// <summary>تحويل لنص SSE</summary>
    public string ToSseFormat()
    {
        var lines = new List<string>();
        
        // ID
        lines.Add($"id: {MessageId}");
        
        // Event type
        if (!string.IsNullOrEmpty(EventType) && EventType != "message")
        {
            lines.Add($"event: {EventType}");
        }
        
        // Data
        if (!string.IsNullOrEmpty(Data))
        {
            // SSE requires each line to start with "data: "
            var dataLines = Data.Split('\n');
            foreach (var line in dataLines)
            {
                lines.Add($"data: {line}");
            }
        }
        
        // End with double newline
        lines.Add(string.Empty);
        
        return string.Join("\n", lines) + "\n";
    }
}

/// <summary>
/// أنواع الرسائل
/// </summary>
public enum MessageType
{
    /// <summary>رسالة عادية</summary>
    Info = 0,
    
    /// <summary>أمر من العميل</summary>
    Command = 1,
    
    /// <summary>استجابة لأمر</summary>
    CommandResponse = 2,
    
    /// <summary>حدث من الخادم</summary>
    Event = 3,
    
    /// <summary>تحديث بيانات</summary>
    DataUpdate = 4,
    
    /// <summary>إشعار</summary>
    Notification = 5,
    
    /// <summary>Heartbeat</summary>
    Heartbeat = 6,
    
    /// <summary>خطأ</summary>
    Error = 7
}
