using Gateway.Shared.Models;

namespace WasmMvcRuntime.Client.Services.Gateway;

/// <summary>
/// Offline Sync Service Interface
/// </summary>
public interface IOfflineSyncService
{
    /// <summary>إضافة عملية إلى Queue</summary>
    Task EnqueueOperationAsync(GatewayRequest request);
    
    /// <summary>معالجة Queue (عند الاتصال)</summary>
    Task ProcessQueueAsync();
    
    /// <summary>مسح Queue</summary>
    Task ClearQueueAsync();
    
    /// <summary>عدد العمليات المعلقة</summary>
    Task<int> GetPendingCountAsync();
    
    /// <summary>هل هناك عمليات معلقة</summary>
    Task<bool> HasPendingOperationsAsync();
    
    /// <summary>تفعيل/تعطيل Auto-sync</summary>
    void SetAutoSync(bool enabled);
    
    /// <summary>حدث عند نجاح معالجة عملية</summary>
    event Action<GatewayRequest, GatewayResponse>? OnOperationProcessed;
    
    /// <summary>حدث عند فشل معالجة عملية</summary>
    event Action<GatewayRequest, Exception>? OnOperationFailed;
}

/// <summary>
/// Queued Operation Model
/// </summary>
public sealed class QueuedOperation
{
    public string Id { get; set; } = Guid.NewGuid().ToString();
    public GatewayRequest Request { get; set; } = new();
    public DateTime QueuedAt { get; set; } = DateTime.UtcNow;
    public int RetryCount { get; set; } = 0;
    public int MaxRetries { get; set; } = 3;
    public DateTime? LastRetryAt { get; set; }
}
