using Gateway.Shared.Models;
using System.Net.Http.Headers;
using System.Text.Json;

namespace Gateway.API.Services;

/// <summary>
/// Backend Proxy Service Implementation
/// </summary>
public sealed class BackendProxyService : IBackendProxyService
{
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly ILogger<BackendProxyService> _logger;
    private readonly BackendEndpoints _endpoints;

    public BackendProxyService(
        IHttpClientFactory httpClientFactory,
        ILogger<BackendProxyService> logger,
        BackendEndpoints endpoints)
    {
        _httpClientFactory = httpClientFactory;
        _logger = logger;
        _endpoints = endpoints;
    }

    public async Task<GatewayResponse> ForwardRequestAsync(
        GatewayRequest request, 
        CancellationToken cancellationToken = default)
    {
        try
        {
            // 1️⃣ تحديد Backend URL
            var backendUrl = ResolveBackendUrl(request.Endpoint);
            
            _logger.LogDebug(
                "Forwarding {RequestId} to backend: {BackendUrl}",
                request.RequestId, backendUrl);

            // 2️⃣ إنشاء HTTP Request
            var httpClient = _httpClientFactory.CreateClient("Backend");
            var httpRequest = CreateHttpRequest(request, backendUrl);

            // 3️⃣ إرسال الطلب
            var httpResponse = await httpClient.SendAsync(httpRequest, cancellationToken);

            // 4️⃣ قراءة الاستجابة
            var responseContent = await httpResponse.Content.ReadAsStringAsync(cancellationToken);

            // 5️⃣ بناء GatewayResponse
            var response = new GatewayResponse
            {
                RequestId = request.RequestId,
                Success = httpResponse.IsSuccessStatusCode,
                StatusCode = (int)httpResponse.StatusCode,
                Data = responseContent,
                Headers = httpResponse.Headers
                    .ToDictionary(h => h.Key, h => string.Join(", ", h.Value)),
                Timestamp = DateTime.UtcNow,
                GatewayInfo = new GatewayInfo
                {
                    Version = "1.0.0",
                    InstanceId = Environment.MachineName,
                    Region = _endpoints.DefaultRegion
                }
            };

            if (!httpResponse.IsSuccessStatusCode)
            {
                response.ErrorMessage = $"Backend returned {httpResponse.StatusCode}";
                response.ErrorDetails = responseContent;
            }

            return response;
        }
        catch (HttpRequestException ex)
        {
            _logger.LogError(ex, "HTTP error forwarding request {RequestId}", request.RequestId);
            
            var errorResponse = GatewayResponse.Error(
                request.RequestId,
                502,
                "Backend service unavailable"
            );
            errorResponse.ErrorDetails = ex.Message;
            return errorResponse;
        }
        catch (TaskCanceledException ex)
        {
            _logger.LogWarning(ex, "Request {RequestId} timed out", request.RequestId);
            
            var timeoutResponse = GatewayResponse.Error(
                request.RequestId,
                504,
                "Gateway timeout"
            );
            timeoutResponse.ErrorDetails = "Request to backend timed out";
            return timeoutResponse;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Unexpected error forwarding request {RequestId}", request.RequestId);
            
            var errorResponse = GatewayResponse.Error(
                request.RequestId,
                500,
                "Internal gateway error"
            );
            errorResponse.ErrorDetails = ex.Message;
            return errorResponse;
        }
    }

    public async Task<bool> HealthCheckAsync(string backendUrl)
    {
        try
        {
            var httpClient = _httpClientFactory.CreateClient("Backend");
            var response = await httpClient.GetAsync($"{backendUrl}/health");
            return response.IsSuccessStatusCode;
        }
        catch
        {
            return false;
        }
    }

    private string ResolveBackendUrl(string endpoint)
    {
        // Routing logic based on endpoint
        // Example: /api/users → https://users-service.azure.com/api/users
        
        if (endpoint.StartsWith("/api/users", StringComparison.OrdinalIgnoreCase))
        {
            return $"{_endpoints.UsersServiceUrl}{endpoint}";
        }
        else if (endpoint.StartsWith("/api/data", StringComparison.OrdinalIgnoreCase))
        {
            return $"{_endpoints.DataServiceUrl}{endpoint}";
        }
        else if (endpoint.StartsWith("/api/auth", StringComparison.OrdinalIgnoreCase))
        {
            return $"{_endpoints.AuthServiceUrl}{endpoint}";
        }
        else
        {
            return $"{_endpoints.DefaultServiceUrl}{endpoint}";
        }
    }

    private HttpRequestMessage CreateHttpRequest(GatewayRequest request, string backendUrl)
    {
        var httpRequest = new HttpRequestMessage
        {
            Method = new HttpMethod(request.Method),
            RequestUri = new Uri(backendUrl)
        };

        // Headers
        foreach (var (key, value) in request.Headers)
        {
            // Skip Host header (will be set automatically)
            if (key.Equals("Host", StringComparison.OrdinalIgnoreCase))
                continue;
                
            httpRequest.Headers.TryAddWithoutValidation(key, value);
        }

        // Body
        if (!string.IsNullOrEmpty(request.Body))
        {
            httpRequest.Content = new StringContent(
                request.Body, 
                System.Text.Encoding.UTF8, 
                "application/json");
        }

        // Query Parameters
        if (request.QueryParams.Any())
        {
            var uriBuilder = new UriBuilder(httpRequest.RequestUri!);
            var query = string.Join("&", request.QueryParams.Select(kv => 
                $"{Uri.EscapeDataString(kv.Key)}={Uri.EscapeDataString(kv.Value)}"));
            
            uriBuilder.Query = query;
            httpRequest.RequestUri = uriBuilder.Uri;
        }

        return httpRequest;
    }
}

/// <summary>
/// Backend Endpoints Configuration
/// </summary>
public sealed class BackendEndpoints
{
    public string DefaultServiceUrl { get; set; } = "http://localhost:7071";
    public string UsersServiceUrl { get; set; } = "http://localhost:7071";
    public string DataServiceUrl { get; set; } = "http://localhost:7071";
    public string AuthServiceUrl { get; set; } = "http://localhost:7071";
    public string DefaultRegion { get; set; } = "Default";
}
