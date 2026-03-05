using Gateway.API.Services;
using Gateway.Shared.Constants;
using Gateway.Shared.Models;
using Microsoft.AspNetCore.Mvc;

namespace Gateway.API.Controllers;

/// <summary>
/// Gateway Controller - نقطة الدخول الرئيسية للـ Gateway
/// </summary>
[ApiController]
[Route("api/gateway")]
public class GatewayController : ControllerBase
{
    private readonly IGatewayOrchestrator _orchestrator;
    private readonly ILogger<GatewayController> _logger;

    public GatewayController(
        IGatewayOrchestrator orchestrator,
        ILogger<GatewayController> logger)
    {
        _orchestrator = orchestrator;
        _logger = logger;
    }

    /// <summary>
    /// Proxy endpoint - توجيه الطلبات إلى Backend
    /// </summary>
    [HttpPost("proxy")]
    [ProducesResponseType(typeof(GatewayResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(GatewayResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(GatewayResponse), StatusCodes.Status500InternalServerError)]
    public async Task<IActionResult> Proxy(
        [FromBody] GatewayRequest request,
        CancellationToken cancellationToken)
    {
        try
        {
            // Validation
            if (string.IsNullOrEmpty(request.Endpoint))
            {
                return BadRequest(GatewayResponse.Error(
                    request.RequestId,
                    400,
                    "Endpoint is required"
                ));
            }

            // Enrich request with headers
            EnrichRequest(request);

            // Process
            var response = await _orchestrator.ProcessRequestAsync(request, cancellationToken);

            // Add response headers
            Response.Headers.Add(GatewayConstants.Headers.RequestId, request.RequestId);
            Response.Headers.Add(GatewayConstants.Headers.ProcessingTime, response.ProcessingTimeMs.ToString());
            Response.Headers.Add(GatewayConstants.Headers.FromCache, response.FromCache.ToString());

            // Return with appropriate status code
            return StatusCode(response.StatusCode, response);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error in Proxy endpoint");
            
            var errorResponse = GatewayResponse.Error(
                request.RequestId,
                500,
                "Internal server error"
            );
            errorResponse.ErrorDetails = ex.Message;
            
            return StatusCode(500, errorResponse);
        }
    }

    /// <summary>
    /// Health Check endpoint
    /// </summary>
    [HttpGet("health")]
    [ProducesResponseType(typeof(HealthCheckResult), StatusCodes.Status200OK)]
    public async Task<IActionResult> Health()
    {
        var metrics = await _orchestrator.GetMetricsAsync();
        
        return Ok(new HealthCheckResult
        {
            Status = "Healthy",
            Timestamp = DateTime.UtcNow,
            Uptime = metrics.Uptime,
            Metrics = metrics
        });
    }

    /// <summary>
    /// Metrics endpoint
    /// </summary>
    [HttpGet("metrics")]
    [ProducesResponseType(typeof(GatewayMetrics), StatusCodes.Status200OK)]
    public async Task<IActionResult> Metrics()
    {
        var metrics = await _orchestrator.GetMetricsAsync();
        return Ok(metrics);
    }

    private void EnrichRequest(GatewayRequest request)
    {
        // Add client info from headers
        if (request.ClientInfo == null)
        {
            request.ClientInfo = new ClientInfo
            {
                UserAgent = Request.Headers.UserAgent.ToString(),
                IpAddress = HttpContext.Connection.RemoteIpAddress?.ToString() ?? "Unknown"
            };
        }

        // Add gateway headers
        if (!request.Headers.ContainsKey(GatewayConstants.Headers.RequestId))
        {
            request.Headers[GatewayConstants.Headers.RequestId] = request.RequestId;
        }

        if (!string.IsNullOrEmpty(request.UserId))
        {
            request.Headers[GatewayConstants.Headers.UserId] = request.UserId;
        }
    }
}

/// <summary>
/// Health Check Result
/// </summary>
public sealed class HealthCheckResult
{
    public string Status { get; set; } = string.Empty;
    public DateTime Timestamp { get; set; }
    public TimeSpan Uptime { get; set; }
    public GatewayMetrics? Metrics { get; set; }
}
