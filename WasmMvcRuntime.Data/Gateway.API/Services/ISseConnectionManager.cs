using Gateway.Shared.Models;

namespace Gateway.API.Services;

/// <summary>
/// SSE Connection Manager - إدارة اتصالات SSE
/// </summary>
public interface ISseConnectionManager
{
    /// <summary>إضافة اتصال جديد</summary>
    Task<string> AddConnectionAsync(string userId, Stream responseStream);
    
    /// <summary>إزالة اتصال</summary>
    Task RemoveConnectionAsync(string connectionId);
    
    /// <summary>إرسال رسالة لاتصال محدد</summary>
    Task SendToConnectionAsync(string connectionId, SseMessage message);
    
    /// <summary>إرسال رسالة لمستخدم محدد (جميع اتصالاته)</summary>
    Task SendToUserAsync(string userId, SseMessage message);
    
    /// <summary>بث رسالة لجميع الاتصالات</summary>
    Task BroadcastAsync(SseMessage message);
    
    /// <summary>عدد الاتصالات النشطة</summary>
    int ActiveConnectionsCount { get; }
    
    /// <summary>الحصول على اتصالات مستخدم</summary>
    IEnumerable<string> GetUserConnections(string userId);
}
