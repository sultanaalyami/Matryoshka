using Gateway.Shared.Models;
using Gateway.Shared.Constants;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.JSInterop;

namespace WasmMvcRuntime.Client.Services.Gateway;

/// <summary>
/// SSE Bidirectional Client Implementation
/// استخدام JavaScript Interop لـ EventSource في WASM
/// </summary>
public sealed class SseBidirectionalClient : ISseBidirectionalClient, IAsyncDisposable
{
    private readonly HttpClient _httpClient;
    private readonly IJSRuntime _jsRuntime;
    private readonly ILogger<SseBidirectionalClient> _logger;
    private readonly JsonSerializerOptions _jsonOptions;
    
    private DotNetObjectReference<SseBidirectionalClient>? _dotNetRef;
    private IJSObjectReference? _eventSourceModule;
    private string? _userId;
    private bool _isConnected;

    public SseBidirectionalClient(
        HttpClient httpClient,
        IJSRuntime jsRuntime,
        ILogger<SseBidirectionalClient> logger)
    {
        _httpClient = httpClient;
        _jsRuntime = jsRuntime;
        _logger = logger;
        
        _jsonOptions = new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true
        };
    }

    public bool IsConnected => _isConnected;

    public event Action<SseMessage>? OnMessageReceived;
    public event Action? OnConnected;
    public event Action? OnDisconnected;
    public event Action<Exception>? OnError;

    public async Task ConnectAsync(string userId)
    {
        if (_isConnected)
        {
            _logger.LogWarning("Already connected to SSE");
            return;
        }

        try
        {
            _userId = userId;
            
            _logger.LogInformation("Connecting to SSE for user: {UserId}", userId);

            // إنشاء DotNetObjectReference للـ callbacks
            _dotNetRef = DotNetObjectReference.Create(this);

            // تحميل JavaScript module
            _eventSourceModule = await _jsRuntime.InvokeAsync<IJSObjectReference>(
                "import", "./js/sse-client.js");

            // إنشاء EventSource
            var sseUrl = $"{_httpClient.BaseAddress}{GatewayConstants.Endpoints.SseConnect}?userId={userId}";
            
            await _eventSourceModule.InvokeVoidAsync(
                "connectEventSource",
                sseUrl,
                _dotNetRef);

            _isConnected = true;
            
            _logger.LogInformation("Connected to SSE successfully");
            OnConnected?.Invoke();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error connecting to SSE");
            OnError?.Invoke(ex);
            throw;
        }
    }

    public async Task DisconnectAsync()
    {
        if (!_isConnected)
        {
            return;
        }

        try
        {
            _logger.LogInformation("Disconnecting from SSE");

            if (_eventSourceModule != null)
            {
                await _eventSourceModule.InvokeVoidAsync("disconnectEventSource");
            }

            _isConnected = false;
            
            _logger.LogInformation("Disconnected from SSE");
            OnDisconnected?.Invoke();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error disconnecting from SSE");
        }
    }

    public async Task SendMessageAsync(SseMessage message)
    {
        try
        {
            _logger.LogDebug(
                "Sending SSE message: {MessageId}, type: {Type}",
                message.MessageId, message.Type);

            var response = await _httpClient.PostAsJsonAsync(
                GatewayConstants.Endpoints.SseSend,
                message);

            response.EnsureSuccessStatusCode();
            
            _logger.LogDebug("SSE message sent successfully: {MessageId}", message.MessageId);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error sending SSE message");
            OnError?.Invoke(ex);
            throw;
        }
    }

    public async Task SendToUserAsync(string targetUserId, string data, string eventType = "message")
    {
        var message = new SseMessage
        {
            Type = MessageType.Command,
            EventType = eventType,
            Data = data,
            To = targetUserId,
            From = _userId ?? "unknown"
        };

        await SendMessageAsync(message);
    }

    public async Task BroadcastAsync(string data, string eventType = "message")
    {
        var message = new SseMessage
        {
            Type = MessageType.Event,
            EventType = eventType,
            Data = data,
            From = _userId ?? "unknown"
        };

        await SendMessageAsync(message);
    }

    /// <summary>
    /// Callback من JavaScript عند استلام رسالة
    /// </summary>
    [JSInvokable]
    public void OnSseMessage(string eventType, string data)
    {
        try
        {
            _logger.LogTrace("Received SSE message: {EventType}", eventType);

            // Parse JSON data
            var message = JsonSerializer.Deserialize<SseMessage>(data, _jsonOptions);
            
            if (message != null)
            {
                OnMessageReceived?.Invoke(message);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error processing SSE message");
            OnError?.Invoke(ex);
        }
    }

    /// <summary>
    /// Callback من JavaScript عند حدوث خطأ
    /// </summary>
    [JSInvokable]
    public void OnSseError(string error)
    {
        _logger.LogError("SSE Error: {Error}", error);
        
        _isConnected = false;
        
        var exception = new Exception($"SSE Error: {error}");
        OnError?.Invoke(exception);
        
        // محاولة إعادة الاتصال بعد 5 ثواني
        _ = Task.Run(async () =>
        {
            await Task.Delay(5000);
            
            if (!_isConnected && !string.IsNullOrEmpty(_userId))
            {
                _logger.LogInformation("Attempting to reconnect to SSE...");
                
                try
                {
                    await ConnectAsync(_userId);
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Failed to reconnect to SSE");
                }
            }
        });
    }

    public async ValueTask DisposeAsync()
    {
        await DisconnectAsync();
        
        if (_eventSourceModule != null)
        {
            await _eventSourceModule.DisposeAsync();
        }
        
        _dotNetRef?.Dispose();
    }
}
