using Microsoft.JSInterop;
using System.Text.Json;

namespace WasmMvcRuntime.Client.Services;

/// <summary>
/// خدمة للاتصال بـ VBackend عبر JavaScript Interop
/// تدعم: REST, SSE, WebSocket RPC
/// </summary>
public sealed class VBackendService : IAsyncDisposable
{
    private readonly IJSRuntime _js;
    private readonly ILogger<VBackendService> _logger;
    private DotNetObjectReference<VBackendService>? _dotNetRef;
    private bool _isInitialized;

    public VBackendService(IJSRuntime js, ILogger<VBackendService> logger)
    {
        _js = js;
        _logger = logger;
    }

    #region Initialization

    /// <summary>
    /// تهيئة الاتصال بـ VBackend
    /// </summary>
    public async Task<bool> InitializeAsync(string baseUrl = "http://localhost:3000")
    {
        if (_isInitialized)
            return true;

        try
        {
            _dotNetRef = DotNetObjectReference.Create(this);

            // تحميل VBackend Client Script
            await _js.InvokeVoidAsync("eval", 
                "if (!window.VBackend) { " +
                "   const script = document.createElement('script'); " +
                "   script.src = '/vbackend-client.js'; " +
                "   script.type = 'module'; " +
                "   document.head.appendChild(script); " +
                "}");

            // انتظار التحميل
            await Task.Delay(500);

            // التحقق من الاتصال
            var health = await HealthCheckAsync();
            _isInitialized = health?.Status == "healthy";

            if (_isInitialized)
            {
                _logger.LogInformation("✅ VBackend initialized successfully");
            }
            else
            {
                _logger.LogWarning("⚠️ VBackend initialization failed - health check failed");
            }

            return _isInitialized;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "❌ VBackend initialization error");
            return false;
        }
    }

    #endregion

    #region REST API Methods

    /// <summary>
    /// تشفير قيمة
    /// </summary>
    public async Task<EncryptionResult> EncryptAsync(string value, string layerName = "default")
    {
        try
        {
            var result = await _js.InvokeAsync<JsonElement>(
                "VBackend.encrypt",
                value,
                layerName
            );

            return JsonSerializer.Deserialize<EncryptionResult>(result.GetRawText()) 
                   ?? new EncryptionResult { Success = false, Error = "Deserialization failed" };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Encryption error");
            return new EncryptionResult
            {
                Success = false,
                Error = ex.Message
            };
        }
    }

    /// <summary>
    /// فك تشفير قيمة
    /// </summary>
    public async Task<EncryptionResult> DecryptAsync(string encryptedValue, string layerName = "default")
    {
        try
        {
            var result = await _js.InvokeAsync<JsonElement>(
                "VBackend.decrypt",
                encryptedValue,
                layerName
            );

            return JsonSerializer.Deserialize<EncryptionResult>(result.GetRawText())
                   ?? new EncryptionResult { Success = false, Error = "Deserialization failed" };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Decryption error");
            return new EncryptionResult
            {
                Success = false,
                Error = ex.Message
            };
        }
    }

    /// <summary>
    /// تشفير دفعة من القيم
    /// </summary>
    public async Task<BatchEncryptionResult> EncryptBatchAsync(string[] values, string layerName = "default")
    {
        try
        {
            var result = await _js.InvokeAsync<JsonElement>(
                "VBackend.encryptBatch",
                values,
                layerName
            );

            return JsonSerializer.Deserialize<BatchEncryptionResult>(result.GetRawText())
                   ?? new BatchEncryptionResult { Success = false };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Batch encryption error");
            return new BatchEncryptionResult
            {
                Success = false,
                Errors = new[] { ex.Message }
            };
        }
    }

    /// <summary>
    /// الحصول على إحصائيات الأداء
    /// </summary>
    public async Task<PerformanceStats?> GetStatsAsync()
    {
        try
        {
            var result = await _js.InvokeAsync<JsonElement>("VBackend.getStats");
            return JsonSerializer.Deserialize<PerformanceStats>(result.GetRawText());
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Get stats error");
            return null;
        }
    }

    /// <summary>
    /// فحص صحة VBackend
    /// </summary>
    public async Task<HealthStatus?> HealthCheckAsync()
    {
        try
        {
            var result = await _js.InvokeAsync<JsonElement>("VBackend.healthCheck");
            return JsonSerializer.Deserialize<HealthStatus>(result.GetRawText());
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Health check error");
            return new HealthStatus
            {
                Status = "unhealthy",
                Error = ex.Message
            };
        }
    }

    #endregion

    #region SSE Methods

    /// <summary>
    /// الاتصال بـ SSE stream
    /// </summary>
    public async Task ConnectSSEAsync()
    {
        try
        {
            await _js.InvokeVoidAsync("VBackend.connectSSE");
            _logger.LogInformation("📡 SSE connected");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "SSE connection error");
        }
    }

    /// <summary>
    /// الاشتراك في حدث SSE
    /// </summary>
    public async Task OnSSEAsync(string eventType, Func<string, Task> callback)
    {
        try
        {
            await _js.InvokeVoidAsync(
                "VBackend.onSSE",
                eventType,
                DotNetObjectReference.Create(new SSECallbackWrapper(callback))
            );
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, $"SSE subscribe error: {eventType}");
        }
    }

    /// <summary>
    /// قطع اتصال SSE
    /// </summary>
    public async Task DisconnectSSEAsync()
    {
        try
        {
            await _js.InvokeVoidAsync("VBackend.disconnectSSE");
            _logger.LogInformation("📡 SSE disconnected");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "SSE disconnect error");
        }
    }

    #endregion

    #region WebSocket RPC Methods

    /// <summary>
    /// الاتصال بـ WebSocket
    /// </summary>
    public async Task<bool> ConnectWSAsync()
    {
        try
        {
            await _js.InvokeVoidAsync("VBackend.connectWS");
            _logger.LogInformation("🔌 WebSocket connected");
            return true;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "WebSocket connection error");
            return false;
        }
    }

    /// <summary>
    /// تشفير عبر WebSocket RPC (أسرع من REST)
    /// </summary>
    public async Task<EncryptionResult> EncryptRPCAsync(string value, string layerName = "default")
    {
        try
        {
            var result = await _js.InvokeAsync<JsonElement>(
                "VBackend.encryptRPC",
                value,
                layerName
            );

            return JsonSerializer.Deserialize<EncryptionResult>(result.GetRawText())
                   ?? new EncryptionResult { Success = false };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "RPC encryption error");
            return new EncryptionResult
            {
                Success = false,
                Error = ex.Message
            };
        }
    }

    /// <summary>
    /// فك تشفير عبر WebSocket RPC
    /// </summary>
    public async Task<EncryptionResult> DecryptRPCAsync(string encryptedValue, string layerName = "default")
    {
        try
        {
            var result = await _js.InvokeAsync<JsonElement>(
                "VBackend.decryptRPC",
                encryptedValue,
                layerName
            );

            return JsonSerializer.Deserialize<EncryptionResult>(result.GetRawText())
                   ?? new EncryptionResult { Success = false };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "RPC decryption error");
            return new EncryptionResult
            {
                Success = false,
                Error = ex.Message
            };
        }
    }

    /// <summary>
    /// قطع اتصال WebSocket
    /// </summary>
    public async Task DisconnectWSAsync()
    {
        try
        {
            await _js.InvokeVoidAsync("VBackend.disconnectWS");
            _logger.LogInformation("🔌 WebSocket disconnected");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "WebSocket disconnect error");
        }
    }

    #endregion

    #region Cleanup

    public async ValueTask DisposeAsync()
    {
        try
        {
            await _js.InvokeVoidAsync("VBackend.disconnectAll");
            _dotNetRef?.Dispose();
            _logger.LogInformation("VBackend service disposed");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Dispose error");
        }
    }

    #endregion
}

#region DTOs

public sealed record EncryptionResult
{
    public bool Success { get; init; }
    public string? Value { get; init; }
    public string? LayerName { get; init; }
    public string? Error { get; init; }
}

public sealed record BatchEncryptionResult
{
    public bool Success { get; init; }
    public List<EncryptionResult> Results { get; init; } = new();
    public int SuccessCount { get; init; }
    public int TotalCount { get; init; }
    public string[] Errors { get; init; } = Array.Empty<string>();
}

public sealed record PerformanceStats
{
    public long TotalOperations { get; init; }
    public double AverageEncryptionTimeMs { get; init; }
    public double AverageDecryptionTimeMs { get; init; }
    public int LayersCreated { get; init; }
    public int ActiveSessions { get; init; }
}

public sealed record HealthStatus
{
    public string Status { get; init; } = "unknown";
    public DateTime Timestamp { get; init; }
    public string? VBackend { get; init; }
    public string? Error { get; init; }
}

#endregion

#region Helpers

internal sealed class SSECallbackWrapper
{
    private readonly Func<string, Task> _callback;

    public SSECallbackWrapper(Func<string, Task> callback)
    {
        _callback = callback;
    }

    [JSInvokable]
    public async Task Invoke(string data)
    {
        await _callback(data);
    }
}

#endregion
