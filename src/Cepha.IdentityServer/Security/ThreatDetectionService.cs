using System.Collections.Concurrent;
using Cepha.IdentityServer.Configuration;
using Cepha.IdentityServer.Stores;

namespace Cepha.IdentityServer.Security;

/// <summary>
/// Real-time threat detection engine for financial-grade identity security.
/// Detects: brute force, credential stuffing, token abuse, anomalous patterns.
/// Uses sliding-window counters per IP/client/user with configurable thresholds.
/// </summary>
public interface IThreatDetectionService
{
    /// <summary>Record an authentication attempt (success or failure).</summary>
    Task RecordAuthAttemptAsync(AuthAttempt attempt, CancellationToken ct = default);

    /// <summary>Check if an IP/client/user is currently blocked.</summary>
    ThreatVerdict EvaluateThreat(string? ipAddress, string? clientId, string? userId);

    /// <summary>Get current threat metrics for monitoring.</summary>
    ThreatMetrics GetMetrics();

    /// <summary>Get active blocks.</summary>
    IReadOnlyList<ActiveBlock> GetActiveBlocks();

    /// <summary>Manually unblock an IP/client.</summary>
    void Unblock(string identifier);
}

public record AuthAttempt
{
    public required string EventType { get; init; } // login, token_request, passkey_auth
    public string? IpAddress { get; init; }
    public string? ClientId { get; init; }
    public string? UserId { get; init; }
    public string? UserAgent { get; init; }
    public bool Success { get; init; }
    public string? FailureReason { get; init; }
    public DateTime Timestamp { get; init; } = DateTime.UtcNow;
}

public record ThreatVerdict
{
    public bool IsBlocked { get; init; }
    public string? BlockReason { get; init; }
    public ThreatLevel Level { get; init; }
    public DateTime? BlockExpiresAt { get; init; }
    public string[] Warnings { get; init; } = [];
}

public record ActiveBlock
{
    public required string Identifier { get; init; }
    public required string Type { get; init; } // ip, client, user
    public required string Reason { get; init; }
    public required DateTime BlockedAt { get; init; }
    public required DateTime ExpiresAt { get; init; }
    public int FailedAttempts { get; init; }
}

public record ThreatMetrics
{
    public long TotalAttempts { get; init; }
    public long FailedAttempts { get; init; }
    public long BlockedAttempts { get; init; }
    public int ActiveIpBlocks { get; init; }
    public int ActiveClientBlocks { get; init; }
    public int ActiveUserBlocks { get; init; }
    public double FailureRate { get; init; }
    public int UniqueIpsLast5Min { get; init; }
    public DateTime? LastThreatDetected { get; init; }
    public string[] RecentThreats { get; init; } = [];
}

public enum ThreatLevel { None, Low, Medium, High, Critical }

public sealed class ThreatDetectionService : IThreatDetectionService
{
    private readonly IdentityServerOptions _options;
    private readonly IAuditStore _auditStore;

    // Sliding window counters: key → (timestamp, count)
    private readonly ConcurrentDictionary<string, SlidingWindow> _failureWindows = new();
    private readonly ConcurrentDictionary<string, BlockEntry> _blocks = new();
    private readonly ConcurrentDictionary<string, DateTime> _recentIps = new();
    private readonly ConcurrentQueue<string> _recentThreats = new();

    // Metrics
    private long _totalAttempts;
    private long _failedAttempts;
    private long _blockedAttempts;
    private DateTime? _lastThreatDetected;

    // Thresholds
    private const int BruteForceThreshold = 5;     // failures per IP in window
    private const int StuffingThreshold = 20;       // failures across all users from one IP
    private const int ClientAbuseThreshold = 50;    // failures per client in window
    private const int WindowSeconds = 300;          // 5-minute sliding window
    private const int BlockDurationMinutes = 30;    // block duration
    private const int EscalatedBlockMinutes = 120;  // repeated offender block

    public ThreatDetectionService(IdentityServerOptions options, IAuditStore auditStore)
    {
        _options = options;
        _auditStore = auditStore;
    }

    public async Task RecordAuthAttemptAsync(AuthAttempt attempt, CancellationToken ct = default)
    {
        Interlocked.Increment(ref _totalAttempts);

        if (attempt.IpAddress != null)
            _recentIps[attempt.IpAddress] = attempt.Timestamp;

        if (!attempt.Success)
        {
            Interlocked.Increment(ref _failedAttempts);

            // Track per-IP failures
            if (attempt.IpAddress != null)
            {
                var ipKey = $"ip:{attempt.IpAddress}";
                var window = _failureWindows.GetOrAdd(ipKey, _ => new SlidingWindow(WindowSeconds));
                window.Record(attempt.Timestamp);

                // Brute force detection
                if (window.Count >= BruteForceThreshold)
                {
                    var blockMins = IsRepeatOffender(ipKey) ? EscalatedBlockMinutes : BlockDurationMinutes;
                    Block(ipKey, "ip", $"Brute force: {window.Count} failures in {WindowSeconds}s", blockMins, window.Count);
                    await AuditThreatAsync("brute_force_detected", attempt, $"failures={window.Count} block={blockMins}min", ct);
                }

                // Credential stuffing: many different users from one IP
                var stuffKey = $"stuff:{attempt.IpAddress}";
                var stuffWindow = _failureWindows.GetOrAdd(stuffKey, _ => new SlidingWindow(WindowSeconds));
                stuffWindow.Record(attempt.Timestamp);

                if (stuffWindow.Count >= StuffingThreshold)
                {
                    Block(ipKey, "ip", $"Credential stuffing: {stuffWindow.Count} attempts from single IP", EscalatedBlockMinutes, stuffWindow.Count);
                    await AuditThreatAsync("credential_stuffing_detected", attempt, $"attempts={stuffWindow.Count}", ct);
                }
            }

            // Track per-client failures
            if (attempt.ClientId != null)
            {
                var clientKey = $"client:{attempt.ClientId}";
                var window = _failureWindows.GetOrAdd(clientKey, _ => new SlidingWindow(WindowSeconds));
                window.Record(attempt.Timestamp);

                if (window.Count >= ClientAbuseThreshold)
                {
                    Block(clientKey, "client", $"Client abuse: {window.Count} failures in {WindowSeconds}s", BlockDurationMinutes, window.Count);
                    await AuditThreatAsync("client_abuse_detected", attempt, $"failures={window.Count}", ct);
                }
            }

            // Track per-user failures (account takeover attempt)
            if (attempt.UserId != null)
            {
                var userKey = $"user:{attempt.UserId}";
                var window = _failureWindows.GetOrAdd(userKey, _ => new SlidingWindow(WindowSeconds));
                window.Record(attempt.Timestamp);

                if (window.Count >= BruteForceThreshold)
                {
                    Block(userKey, "user", $"Account takeover attempt: {window.Count} failures", BlockDurationMinutes, window.Count);
                    await AuditThreatAsync("account_takeover_attempt", attempt, $"failures={window.Count}", ct);
                }
            }
        }

        CleanupExpired();
    }

    public ThreatVerdict EvaluateThreat(string? ipAddress, string? clientId, string? userId)
    {
        var warnings = new List<string>();
        var now = DateTime.UtcNow;

        // Check IP block
        if (ipAddress != null && _blocks.TryGetValue($"ip:{ipAddress}", out var ipBlock) && ipBlock.ExpiresAt > now)
        {
            Interlocked.Increment(ref _blockedAttempts);
            return new ThreatVerdict
            {
                IsBlocked = true,
                BlockReason = ipBlock.Reason,
                Level = ThreatLevel.Critical,
                BlockExpiresAt = ipBlock.ExpiresAt
            };
        }

        // Check client block
        if (clientId != null && _blocks.TryGetValue($"client:{clientId}", out var clientBlock) && clientBlock.ExpiresAt > now)
        {
            Interlocked.Increment(ref _blockedAttempts);
            return new ThreatVerdict
            {
                IsBlocked = true,
                BlockReason = clientBlock.Reason,
                Level = ThreatLevel.High,
                BlockExpiresAt = clientBlock.ExpiresAt
            };
        }

        // Check user block
        if (userId != null && _blocks.TryGetValue($"user:{userId}", out var userBlock) && userBlock.ExpiresAt > now)
        {
            Interlocked.Increment(ref _blockedAttempts);
            return new ThreatVerdict
            {
                IsBlocked = true,
                BlockReason = userBlock.Reason,
                Level = ThreatLevel.High,
                BlockExpiresAt = userBlock.ExpiresAt
            };
        }

        // Check warning thresholds (not blocked yet but approaching)
        var level = ThreatLevel.None;
        if (ipAddress != null)
        {
            var ipKey = $"ip:{ipAddress}";
            if (_failureWindows.TryGetValue(ipKey, out var w) && w.Count > 0)
            {
                var ratio = (double)w.Count / BruteForceThreshold;
                if (ratio >= 0.8) { level = ThreatLevel.Medium; warnings.Add($"IP approaching brute force threshold ({w.Count}/{BruteForceThreshold})"); }
                else if (ratio >= 0.5) { level = ThreatLevel.Low; warnings.Add($"Elevated failure rate from IP ({w.Count}/{BruteForceThreshold})"); }
            }
        }

        return new ThreatVerdict { IsBlocked = false, Level = level, Warnings = warnings.ToArray() };
    }

    public ThreatMetrics GetMetrics()
    {
        var now = DateTime.UtcNow;
        var activeIp = _blocks.Count(b => b.Key.StartsWith("ip:") && b.Value.ExpiresAt > now);
        var activeClient = _blocks.Count(b => b.Key.StartsWith("client:") && b.Value.ExpiresAt > now);
        var activeUser = _blocks.Count(b => b.Key.StartsWith("user:") && b.Value.ExpiresAt > now);
        var recentIps = _recentIps.Count(r => r.Value > now.AddMinutes(-5));
        var total = Interlocked.Read(ref _totalAttempts);
        var failed = Interlocked.Read(ref _failedAttempts);

        return new ThreatMetrics
        {
            TotalAttempts = total,
            FailedAttempts = failed,
            BlockedAttempts = Interlocked.Read(ref _blockedAttempts),
            ActiveIpBlocks = activeIp,
            ActiveClientBlocks = activeClient,
            ActiveUserBlocks = activeUser,
            FailureRate = total > 0 ? (double)failed / total : 0,
            UniqueIpsLast5Min = recentIps,
            LastThreatDetected = _lastThreatDetected,
            RecentThreats = _recentThreats.ToArray()
        };
    }

    public IReadOnlyList<ActiveBlock> GetActiveBlocks()
    {
        var now = DateTime.UtcNow;
        return _blocks
            .Where(b => b.Value.ExpiresAt > now)
            .Select(b => new ActiveBlock
            {
                Identifier = b.Key,
                Type = b.Key.Split(':')[0],
                Reason = b.Value.Reason,
                BlockedAt = b.Value.BlockedAt,
                ExpiresAt = b.Value.ExpiresAt,
                FailedAttempts = b.Value.FailedAttempts
            })
            .ToList();
    }

    public void Unblock(string identifier) => _blocks.TryRemove(identifier, out _);

    private void Block(string key, string type, string reason, int durationMinutes, int failedCount)
    {
        var entry = new BlockEntry(reason, DateTime.UtcNow, DateTime.UtcNow.AddMinutes(durationMinutes), failedCount);
        _blocks[key] = entry;
        _lastThreatDetected = DateTime.UtcNow;

        var threat = $"[{DateTime.UtcNow:HH:mm:ss}] {type.ToUpper()} BLOCK: {key} — {reason}";
        _recentThreats.Enqueue(threat);
        while (_recentThreats.Count > 20) _recentThreats.TryDequeue(out _);
    }

    private bool IsRepeatOffender(string key)
        => _blocks.TryGetValue(key, out var prev) && prev.ExpiresAt > DateTime.UtcNow.AddMinutes(-60);

    private async Task AuditThreatAsync(string eventType, AuthAttempt attempt, string details, CancellationToken ct)
    {
        try
        {
            await _auditStore.AppendAsync(new Models.AuditEntry
            {
                EventType = eventType,
                SubjectId = attempt.UserId,
                ClientId = attempt.ClientId,
                IpAddress = attempt.IpAddress,
                UserAgent = attempt.UserAgent,
                Success = false,
                Details = details
            }, ct);
        }
        catch { /* audit failure must not break auth flow */ }
    }

    private void CleanupExpired()
    {
        var cutoff = DateTime.UtcNow.AddSeconds(-WindowSeconds * 2);
        foreach (var kv in _failureWindows)
        {
            kv.Value.Cleanup(cutoff);
            if (kv.Value.Count == 0) _failureWindows.TryRemove(kv.Key, out _);
        }

        foreach (var kv in _blocks)
            if (kv.Value.ExpiresAt < DateTime.UtcNow) _blocks.TryRemove(kv.Key, out _);

        foreach (var kv in _recentIps)
            if (kv.Value < cutoff) _recentIps.TryRemove(kv.Key, out _);
    }

    private record BlockEntry(string Reason, DateTime BlockedAt, DateTime ExpiresAt, int FailedAttempts);

    /// <summary>Thread-safe sliding window counter.</summary>
    private sealed class SlidingWindow
    {
        private readonly int _windowSeconds;
        private readonly ConcurrentQueue<DateTime> _timestamps = new();

        public SlidingWindow(int windowSeconds) => _windowSeconds = windowSeconds;

        public void Record(DateTime timestamp)
        {
            _timestamps.Enqueue(timestamp);
            Cleanup(DateTime.UtcNow.AddSeconds(-_windowSeconds));
        }

        public int Count
        {
            get
            {
                Cleanup(DateTime.UtcNow.AddSeconds(-_windowSeconds));
                return _timestamps.Count;
            }
        }

        public void Cleanup(DateTime cutoff)
        {
            while (_timestamps.TryPeek(out var ts) && ts < cutoff)
                _timestamps.TryDequeue(out _);
        }
    }
}
