using WasmMvcRuntime.Client.Services.Gateway;
using Microsoft.Extensions.DependencyInjection;

namespace WasmMvcRuntime.Client.Extensions;

/// <summary>
/// Gateway Service Extensions
/// </summary>
public static class GatewayServiceExtensions
{
    /// <summary>
    /// إضافة خدمات Gateway للـ Client
    /// </summary>
    public static IServiceCollection AddGatewayServices(
        this IServiceCollection services,
        string gatewayBaseUrl)
    {
        // HttpClient للـ Gateway
        services.AddHttpClient<IGatewayClient, GatewayClient>(client =>
        {
            client.BaseAddress = new Uri(gatewayBaseUrl);
            client.Timeout = TimeSpan.FromSeconds(30);
        });

        // SSE Bidirectional Client
        services.AddScoped<ISseBidirectionalClient, SseBidirectionalClient>();

        // Offline Sync Service
        services.AddScoped<IOfflineSyncService, OfflineSyncService>();

        return services;
    }

    /// <summary>
    /// إضافة خدمات Gateway مع Configuration
    /// </summary>
    public static IServiceCollection AddGatewayServices(
        this IServiceCollection services,
        Action<GatewayClientOptions> configureOptions)
    {
        var options = new GatewayClientOptions();
        configureOptions(options);

        services.AddSingleton(options);

        return services.AddGatewayServices(options.GatewayBaseUrl);
    }
}

/// <summary>
/// Gateway Client Options
/// </summary>
public sealed class GatewayClientOptions
{
    public string GatewayBaseUrl { get; set; } = "https://localhost:5001";
    public bool EnableOfflineMode { get; set; } = true;
    public bool AutoConnectSse { get; set; } = false;
    public int RequestTimeoutSeconds { get; set; } = 30;
}
