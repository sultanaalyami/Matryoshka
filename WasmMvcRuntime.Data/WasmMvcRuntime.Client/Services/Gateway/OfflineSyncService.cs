using Gateway.Shared.Models;
using Microsoft.Extensions.Logging;
using System.Text.Json;
using Microsoft.JSInterop;

namespace WasmMvcRuntime.Client.Services.Gateway;

/// <summary>
/// Offline Sync Service Implementation
/// استخدام IndexedDB للتخزين المحلي
/// </summary>
public sealed class OfflineSyncService : IOfflineSyncService, IAsyncDisposable
{
    private readonly IGatewayClient _gatewayClient;
    private readonly IJSRuntime _jsRuntime;
    private readonly ILogger<OfflineSyncService> _logger;
    private readonly JsonSerializerOptions _jsonOptions;
    
    private IJSObjectReference? _indexedDbModule;
    private bool _autoSyncEnabled = true;
    private bool _isProcessing = false;
    
    private const string DbName = "matryoshka-offline";
    private const string StoreName = "operations";

    public OfflineSyncService(
        IGatewayClient gatewayClient,
        IJSRuntime jsRuntime,
        ILogger<OfflineSyncService> logger)
    {
        _gatewayClient = gatewayClient;
        _jsRuntime = jsRuntime;
        _logger = logger;
        
        _jsonOptions = new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true
        };
    }

    public event Action<GatewayRequest, GatewayResponse>? OnOperationProcessed;
    public event Action<GatewayRequest, Exception>? OnOperationFailed;

    public void SetAutoSync(bool enabled)
    {
        _autoSyncEnabled = enabled;
        _logger.LogInformation("Auto-sync {Status}", enabled ? "enabled" : "disabled");
    }

    public async Task EnqueueOperationAsync(GatewayRequest request)
    {
        try
        {
            await EnsureIndexedDbInitializedAsync();

            var operation = new QueuedOperation
            {
                Request = request,
                QueuedAt = DateTime.UtcNow
            };

            _logger.LogInformation(
                "Enqueueing operation {OperationId}: {Method} {Endpoint}",
                operation.Id, request.Method, request.Endpoint);

            // حفظ في IndexedDB
            await _indexedDbModule!.InvokeVoidAsync(
                "addOperation",
                DbName,
                StoreName,
                operation.Id,
                JsonSerializer.Serialize(operation, _jsonOptions));

            // Auto-process إذا كان مُفعّل
            if (_autoSyncEnabled)
            {
                _ = Task.Run(ProcessQueueAsync);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error enqueueing operation");
            throw;
        }
    }

    public async Task ProcessQueueAsync()
    {
        if (_isProcessing)
        {
            _logger.LogDebug("Queue processing already in progress");
            return;
        }

        try
        {
            _isProcessing = true;
            
            await EnsureIndexedDbInitializedAsync();

            _logger.LogInformation("Processing offline queue...");

            // الحصول على جميع العمليات
            var operationsJson = await _indexedDbModule!.InvokeAsync<string>(
                "getAllOperations",
                DbName,
                StoreName);

            if (string.IsNullOrEmpty(operationsJson))
            {
                _logger.LogDebug("Queue is empty");
                return;
            }

            var operations = JsonSerializer.Deserialize<List<QueuedOperation>>(
                operationsJson,
                _jsonOptions);

            if (operations == null || operations.Count == 0)
            {
                return;
            }

            _logger.LogInformation("Found {Count} operations in queue", operations.Count);

            // معالجة كل عملية
            foreach (var operation in operations.OrderBy(o => o.QueuedAt))
            {
                await ProcessOperationAsync(operation);
            }

            _logger.LogInformation("Queue processing completed");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error processing queue");
        }
        finally
        {
            _isProcessing = false;
        }
    }

    public async Task ClearQueueAsync()
    {
        try
        {
            await EnsureIndexedDbInitializedAsync();

            await _indexedDbModule!.InvokeVoidAsync(
                "clearOperations",
                DbName,
                StoreName);

            _logger.LogInformation("Queue cleared");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error clearing queue");
            throw;
        }
    }

    public async Task<int> GetPendingCountAsync()
    {
        try
        {
            await EnsureIndexedDbInitializedAsync();

            var count = await _indexedDbModule!.InvokeAsync<int>(
                "getOperationsCount",
                DbName,
                StoreName);

            return count;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting pending count");
            return 0;
        }
    }

    public async Task<bool> HasPendingOperationsAsync()
    {
        var count = await GetPendingCountAsync();
        return count > 0;
    }

    private async Task ProcessOperationAsync(QueuedOperation operation)
    {
        try
        {
            _logger.LogDebug(
                "Processing operation {OperationId}: {Method} {Endpoint}",
                operation.Id, operation.Request.Method, operation.Request.Endpoint);

            // إرسال الطلب عبر Gateway
            var response = await _gatewayClient.SendAsync(operation.Request);

            if (response.Success)
            {
                // نجحت العملية - حذف من Queue
                await DeleteOperationAsync(operation.Id);
                
                _logger.LogInformation(
                    "Operation {OperationId} processed successfully",
                    operation.Id);

                OnOperationProcessed?.Invoke(operation.Request, response);
            }
            else
            {
                // فشلت العملية - retry أو delete
                await HandleFailedOperationAsync(operation, new Exception(response.ErrorMessage));
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex,
                "Error processing operation {OperationId}",
                operation.Id);

            await HandleFailedOperationAsync(operation, ex);
        }
    }

    private async Task HandleFailedOperationAsync(QueuedOperation operation, Exception ex)
    {
        operation.RetryCount++;
        operation.LastRetryAt = DateTime.UtcNow;

        if (operation.RetryCount >= operation.MaxRetries)
        {
            // تجاوز عدد المحاولات - delete
            await DeleteOperationAsync(operation.Id);
            
            _logger.LogWarning(
                "Operation {OperationId} exceeded max retries - removed from queue",
                operation.Id);

            OnOperationFailed?.Invoke(operation.Request, ex);
        }
        else
        {
            // تحديث في Queue للمحاولة القادمة
            await _indexedDbModule!.InvokeVoidAsync(
                "updateOperation",
                DbName,
                StoreName,
                operation.Id,
                JsonSerializer.Serialize(operation, _jsonOptions));

            _logger.LogWarning(
                "Operation {OperationId} failed - will retry ({RetryCount}/{MaxRetries})",
                operation.Id, operation.RetryCount, operation.MaxRetries);
        }
    }

    private async Task DeleteOperationAsync(string operationId)
    {
        await _indexedDbModule!.InvokeVoidAsync(
            "deleteOperation",
            DbName,
            StoreName,
            operationId);
    }

    private async Task EnsureIndexedDbInitializedAsync()
    {
        if (_indexedDbModule == null)
        {
            _indexedDbModule = await _jsRuntime.InvokeAsync<IJSObjectReference>(
                "import", "./js/indexed-db.js");

            // Initialize DB
            await _indexedDbModule.InvokeVoidAsync(
                "initializeDb",
                DbName,
                StoreName);
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (_indexedDbModule != null)
        {
            await _indexedDbModule.DisposeAsync();
        }
    }
}
