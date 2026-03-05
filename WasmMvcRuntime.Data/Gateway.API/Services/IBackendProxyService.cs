using Gateway.Shared.Models;

namespace Gateway.API.Services;

/// <summary>
/// Backend Proxy Service - يوجه الطلبات للـ Serverless Backend
/// </summary>
public interface IBackendProxyService
{
    /// <summary>توجيه طلب إلى Backend</summary>
    Task<GatewayResponse> ForwardRequestAsync(GatewayRequest request, CancellationToken cancellationToken = default);
    
    /// <summary>التحقق من صحة Backend</summary>
    Task<bool> HealthCheckAsync(string backendUrl);
}
