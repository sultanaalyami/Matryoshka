using Gateway.API.Services;
using Gateway.Shared.Constants;
using Gateway.Shared.Models;
using Microsoft.AspNetCore.Mvc;
using System.Text;

namespace Gateway.API.Controllers;

/// <summary>
/// SSE Controller - Server-Sent Events (Bidirectional)
/// </summary>
[ApiController]
[Route("api/gateway/sse")]
public class SseController : ControllerBase
{
    private readonly ISseConnectionManager _connectionManager;
    private readonly ILogger<SseController> _logger;

    public SseController(
        ISseConnectionManager connectionManager,
        ILogger<SseController> logger)
    {
        _connectionManager = connectionManager;
        _logger = logger;
    }

    /// <summary>
    /// SSE Connect - إنشاء اتصال SSE
    /// </summary>
    [HttpGet("connect")]
    public async Task Connect([FromQuery] string userId)
    {
        if (string.IsNullOrEmpty(userId))
        {
            Response.StatusCode = 400;
            await Response.WriteAsync("userId is required");
            return;
        }

        _logger.LogInformation("SSE connection request from user: {UserId}", userId);

        // Set SSE headers
        Response.Headers.Add("Content-Type", "text/event-stream");
        Response.Headers.Add("Cache-Control", "no-cache");
        Response.Headers.Add("Connection", "keep-alive");
        Response.Headers.Add("X-Accel-Buffering", "no"); // Nginx compatibility

        // Register connection
        var connectionId = await _connectionManager.AddConnectionAsync(userId, Response.Body);

        try
        {
            // Keep connection alive
            while (!HttpContext.RequestAborted.IsCancellationRequested)
            {
                await Task.Delay(TimeSpan.FromSeconds(GatewayConstants.Timeouts.SseHeartbeatSeconds), 
                    HttpContext.RequestAborted);

                // Send heartbeat
                var heartbeat = new SseMessage
                {
                    Type = MessageType.Heartbeat,
                    EventType = GatewayConstants.SseEvents.Heartbeat,
                    Data = System.Text.Json.JsonSerializer.Serialize(new
                    {
                        timestamp = DateTime.UtcNow,
                        connectionId
                    })
                };

                await _connectionManager.SendToConnectionAsync(connectionId, heartbeat);
            }
        }
        catch (OperationCanceledException)
        {
            _logger.LogInformation(
                "SSE connection cancelled for user: {UserId}, connection: {ConnectionId}",
                userId, connectionId);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex,
                "Error in SSE connection for user: {UserId}, connection: {ConnectionId}",
                userId, connectionId);
        }
        finally
        {
            // Cleanup
            await _connectionManager.RemoveConnectionAsync(connectionId);
            _logger.LogInformation(
                "SSE connection closed for user: {UserId}, connection: {ConnectionId}",
                userId, connectionId);
        }
    }

    /// <summary>
    /// SSE Send - إرسال رسالة من العميل (Command)
    /// </summary>
    [HttpPost("send")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Send([FromBody] SseMessage message)
    {
        try
        {
            if (message == null)
            {
                return BadRequest(new { error = "Message is required" });
            }

            _logger.LogDebug(
                "Received SSE message: {MessageId}, type: {Type}, to: {To}",
                message.MessageId, message.Type, message.To ?? "broadcast");

            // Route message
            if (!string.IsNullOrEmpty(message.To))
            {
                // Send to specific user
                await _connectionManager.SendToUserAsync(message.To, message);
            }
            else
            {
                // Broadcast to all
                await _connectionManager.BroadcastAsync(message);
            }

            return Ok(new
            {
                success = true,
                messageId = message.MessageId,
                timestamp = DateTime.UtcNow
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error sending SSE message");
            return StatusCode(500, new { error = "Failed to send message" });
        }
    }

    /// <summary>
    /// SSE Stats - إحصائيات الاتصالات
    /// </summary>
    [HttpGet("stats")]
    [ProducesResponseType(typeof(SseStats), StatusCodes.Status200OK)]
    public IActionResult Stats()
    {
        return Ok(new SseStats
        {
            ActiveConnections = _connectionManager.ActiveConnectionsCount,
            Timestamp = DateTime.UtcNow
        });
    }

    /// <summary>
    /// SSE Broadcast - بث رسالة (Admin only في الإنتاج)
    /// </summary>
    [HttpPost("broadcast")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> Broadcast([FromBody] SseMessage message)
    {
        try
        {
            await _connectionManager.BroadcastAsync(message);
            
            return Ok(new
            {
                success = true,
                messageId = message.MessageId,
                connections = _connectionManager.ActiveConnectionsCount,
                timestamp = DateTime.UtcNow
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error broadcasting message");
            return StatusCode(500, new { error = "Failed to broadcast" });
        }
    }
}

/// <summary>
/// SSE Stats Model
/// </summary>
public sealed class SseStats
{
    public int ActiveConnections { get; set; }
    public DateTime Timestamp { get; set; }
}
