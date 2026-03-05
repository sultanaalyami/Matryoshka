using Gateway.Shared.Models;
using System.Collections.Concurrent;
using System.Text;

namespace Gateway.API.Services;

/// <summary>
/// SSE Connection Manager Implementation
/// </summary>
public sealed class SseConnectionManager : ISseConnectionManager, IDisposable
{
    private readonly ConcurrentDictionary<string, SseConnection> _connections = new();
    private readonly ConcurrentDictionary<string, HashSet<string>> _userConnections = new();
    private readonly ILogger<SseConnectionManager> _logger;
    private readonly SemaphoreSlim _writeLock = new(1, 1);

    public SseConnectionManager(ILogger<SseConnectionManager> logger)
    {
        _logger = logger;
    }

    public int ActiveConnectionsCount => _connections.Count;

    public async Task<string> AddConnectionAsync(string userId, Stream responseStream)
    {
        var connectionId = Guid.NewGuid().ToString();
        
        var connection = new SseConnection
        {
            ConnectionId = connectionId,
            UserId = userId,
            Stream = responseStream,
            ConnectedAt = DateTime.UtcNow
        };

        if (_connections.TryAdd(connectionId, connection))
        {
            // Track user connections
            _userConnections.AddOrUpdate(
                userId,
                _ => new HashSet<string> { connectionId },
                (_, existing) =>
                {
                    existing.Add(connectionId);
                    return existing;
                });

            _logger.LogInformation(
                "SSE connection added: {ConnectionId} for user {UserId}. Total: {Count}",
                connectionId, userId, _connections.Count);

            // Send welcome message
            await SendToConnectionAsync(connectionId, new SseMessage
            {
                Type = MessageType.Info,
                EventType = "connected",
                Data = System.Text.Json.JsonSerializer.Serialize(new
                {
                    connectionId,
                    userId,
                    timestamp = DateTime.UtcNow
                })
            });
        }

        return connectionId;
    }

    public async Task RemoveConnectionAsync(string connectionId)
    {
        if (_connections.TryRemove(connectionId, out var connection))
        {
            // Remove from user connections tracking
            if (_userConnections.TryGetValue(connection.UserId, out var userConns))
            {
                userConns.Remove(connectionId);
                
                if (userConns.Count == 0)
                {
                    _userConnections.TryRemove(connection.UserId, out _);
                }
            }

            _logger.LogInformation(
                "SSE connection removed: {ConnectionId} for user {UserId}. Total: {Count}",
                connectionId, connection.UserId, _connections.Count);

            // Dispose stream
            await connection.Stream.DisposeAsync();
        }
    }

    public async Task SendToConnectionAsync(string connectionId, SseMessage message)
    {
        if (_connections.TryGetValue(connectionId, out var connection))
        {
            await SendMessageAsync(connection, message);
        }
    }

    public async Task SendToUserAsync(string userId, SseMessage message)
    {
        if (_userConnections.TryGetValue(userId, out var connectionIds))
        {
            var tasks = connectionIds
                .Where(id => _connections.ContainsKey(id))
                .Select(id => SendToConnectionAsync(id, message));

            await Task.WhenAll(tasks);
        }
    }

    public async Task BroadcastAsync(SseMessage message)
    {
        var tasks = _connections.Values
            .Select(conn => SendMessageAsync(conn, message));

        await Task.WhenAll(tasks);
        
        _logger.LogDebug(
            "Broadcasted message {MessageId} to {Count} connections",
            message.MessageId, _connections.Count);
    }

    public IEnumerable<string> GetUserConnections(string userId)
    {
        if (_userConnections.TryGetValue(userId, out var connectionIds))
        {
            return connectionIds.ToList();
        }
        
        return Enumerable.Empty<string>();
    }

    private async Task SendMessageAsync(SseConnection connection, SseMessage message)
    {
        try
        {
            await _writeLock.WaitAsync();
            
            try
            {
                var sseData = message.ToSseFormat();
                var bytes = Encoding.UTF8.GetBytes(sseData);
                
                await connection.Stream.WriteAsync(bytes, 0, bytes.Length);
                await connection.Stream.FlushAsync();
                
                connection.LastMessageAt = DateTime.UtcNow;
                
                _logger.LogTrace(
                    "Sent message {MessageId} to connection {ConnectionId}",
                    message.MessageId, connection.ConnectionId);
            }
            finally
            {
                _writeLock.Release();
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex,
                "Failed to send message to connection {ConnectionId}",
                connection.ConnectionId);
            
            // Connection might be dead, remove it
            await RemoveConnectionAsync(connection.ConnectionId);
        }
    }

    public void Dispose()
    {
        _writeLock?.Dispose();
    }
}

/// <summary>
/// SSE Connection Model
/// </summary>
internal sealed class SseConnection
{
    public string ConnectionId { get; set; } = string.Empty;
    public string UserId { get; set; } = string.Empty;
    public Stream Stream { get; set; } = null!;
    public DateTime ConnectedAt { get; set; }
    public DateTime LastMessageAt { get; set; }
}
