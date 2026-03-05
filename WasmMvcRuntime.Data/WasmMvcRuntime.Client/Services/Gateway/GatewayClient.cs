using Gateway.Shared.Models;
using Gateway.Shared.Constants;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Logging;

namespace WasmMvcRuntime.Client.Services.Gateway;

/// <summary>
/// Gateway Client Implementation
/// </summary>
public sealed class GatewayClient : IGatewayClient
{
    private readonly HttpClient _httpClient;
    private readonly ILogger<GatewayClient> _logger;
    private readonly JsonSerializerOptions _jsonOptions;
    private string? _userId;

    public GatewayClient(
        HttpClient httpClient,
        ILogger<GatewayClient> logger)
    {
        _httpClient = httpClient;
        _logger = logger;
        
        _jsonOptions = new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true
        };
    }

    /// <summary>تعيين UserId للطلبات</summary>
    public void SetUserId(string userId)
    {
        _userId = userId;
    }

    public async Task<GatewayResponse> SendAsync(
        GatewayRequest request, 
        CancellationToken cancellationToken = default)
    {
        try
        {
            // Enrich request
            if (!string.IsNullOrEmpty(_userId) && string.IsNullOrEmpty(request.UserId))
            {
                request.UserId = _userId;
            }

            _logger.LogDebug(
                "Sending request {RequestId}: {Method} {Endpoint}",
                request.RequestId, request.Method, request.Endpoint);

            // Send to Gateway
            var httpResponse = await _httpClient.PostAsJsonAsync(
                GatewayConstants.Endpoints.Proxy,
                request,
                cancellationToken);

            // Parse response
            var response = await httpResponse.Content.ReadFromJsonAsync<GatewayResponse>(
                _jsonOptions,
                cancellationToken);

            if (response == null)
            {
                return GatewayResponse.Error(
                    request.RequestId,
                    500,
                    "Failed to parse gateway response");
            }

            _logger.LogDebug(
                "Received response {RequestId}: {StatusCode} in {ProcessingTime}ms",
                response.RequestId, response.StatusCode, response.ProcessingTimeMs);

            return response;
        }
        catch (HttpRequestException ex)
        {
            _logger.LogError(ex, "HTTP error sending request {RequestId}", request.RequestId);
            
            return GatewayResponse.Error(
                request.RequestId,
                503,
                "Gateway unavailable"
            );
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error sending request {RequestId}", request.RequestId);
            
            return GatewayResponse.Error(
                request.RequestId,
                500,
                "Client error occurred"
            );
        }
    }

    public async Task<GatewayResponse> GetAsync(
        string endpoint, 
        Dictionary<string, string>? queryParams = null)
    {
        var request = new GatewayRequest
        {
            Endpoint = endpoint,
            Method = "GET",
            QueryParams = queryParams ?? new Dictionary<string, string>(),
            EnableCache = true
        };

        return await SendAsync(request);
    }

    public async Task<GatewayResponse> PostAsync(string endpoint, object? body = null)
    {
        var request = new GatewayRequest
        {
            Endpoint = endpoint,
            Method = "POST",
            Body = body != null ? JsonSerializer.Serialize(body, _jsonOptions) : null,
            EnableCache = false
        };

        return await SendAsync(request);
    }

    public async Task<GatewayResponse> PutAsync(string endpoint, object? body = null)
    {
        var request = new GatewayRequest
        {
            Endpoint = endpoint,
            Method = "PUT",
            Body = body != null ? JsonSerializer.Serialize(body, _jsonOptions) : null,
            EnableCache = false
        };

        return await SendAsync(request);
    }

    public async Task<GatewayResponse> DeleteAsync(string endpoint)
    {
        var request = new GatewayRequest
        {
            Endpoint = endpoint,
            Method = "DELETE",
            EnableCache = false
        };

        return await SendAsync(request);
    }

    public async Task<HealthCheckResult?> GetHealthAsync()
    {
        try
        {
            return await _httpClient.GetFromJsonAsync<HealthCheckResult>(
                GatewayConstants.Endpoints.Health,
                _jsonOptions);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting health status");
            return null;
        }
    }

    public async Task<GatewayMetrics?> GetMetricsAsync()
    {
        try
        {
            return await _httpClient.GetFromJsonAsync<GatewayMetrics>(
                GatewayConstants.Endpoints.Metrics,
                _jsonOptions);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting metrics");
            return null;
        }
    }
}
