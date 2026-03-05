namespace Gateway.API.Services;

/// <summary>
/// Cache Service Interface
/// </summary>
public interface ICacheService
{
    /// <summary>الحصول على قيمة من Cache</summary>
    Task<T?> GetAsync<T>(string key) where T : class;
    
    /// <summary>حفظ قيمة في Cache</summary>
    Task SetAsync<T>(string key, T value, TimeSpan? expiration = null) where T : class;
    
    /// <summary>حذف قيمة من Cache</summary>
    Task RemoveAsync(string key);
    
    /// <summary>التحقق من وجود مفتاح</summary>
    Task<bool> ExistsAsync(string key);
    
    /// <summary>مسح Cache بالكامل</summary>
    Task ClearAsync();
}
