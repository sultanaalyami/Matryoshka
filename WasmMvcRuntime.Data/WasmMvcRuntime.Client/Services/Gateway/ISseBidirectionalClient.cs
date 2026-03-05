using Gateway.Shared.Models;
using Gateway.Shared.Constants;

namespace WasmMvcRuntime.Client.Services.Gateway;

/// <summary>
/// SSE Bidirectional Client Interface
/// </summary>
public interface ISseBidirectionalClient
{
    /// <summary>الاتصال بـ SSE</summary>
    Task ConnectAsync(string userId);
    
    /// <summary>قطع الاتصال</summary>
    Task DisconnectAsync();
    
    /// <summary>إرسال رسالة (Command)</summary>
    Task SendMessageAsync(SseMessage message);
    
    /// <summary>إرسال command لمستخدم محدد</summary>
    Task SendToUserAsync(string targetUserId, string data, string eventType = "message");
    
    /// <summary>Broadcast لجميع المستخدمين</summary>
    Task BroadcastAsync(string data, string eventType = "message");
    
    /// <summary>هل الاتصال نشط</summary>
    bool IsConnected { get; }
    
    /// <summary>حدث عند استلام رسالة</summary>
    event Action<SseMessage>? OnMessageReceived;
    
    /// <summary>حدث عند الاتصال</summary>
    event Action? OnConnected;
    
    /// <summary>حدث عند قطع الاتصال</summary>
    event Action? OnDisconnected;
    
    /// <summary>حدث عند حدوث خطأ</summary>
    event Action<Exception>? OnError;
}
