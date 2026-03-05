using System.Collections.Concurrent;
using System.Text;
using System.Text.Json;
using Cepha.IdentityServer.Configuration;
using Cepha.IdentityServer.Stores;

namespace Cepha.IdentityServer.Security;

/// <summary>
/// Incident notification service for critical security events.
/// Fires webhooks, logs critical events, and triggers auto-remediation.
/// </summary>
public interface IIncidentNotifier
{
    /// <summary>Notify a critical security incident (Merkle tampering, audit chain break, etc.).</summary>
    Task NotifyAsync(SecurityIncident incident, CancellationToken ct = default);

    /// <summary>Get recent incidents for monitoring.</summary>
    IReadOnlyList<SecurityIncident> GetRecentIncidents();

    /// <summary>Register a webhook URL for incident notifications.</summary>
    void RegisterWebhook(string url);

    /// <summary>Get registered webhook URLs.</summary>
    IReadOnlyList<string> GetWebhooks();
}

public record SecurityIncident
{
    public string Id { get; init; } = Guid.NewGuid().ToString("N");
    public required string Type { get; init; }
    public required IncidentSeverity Severity { get; init; }
    public required string Title { get; init; }
    public required string Description { get; init; }
    public string? SourceIp { get; init; }
    public string? ClientId { get; init; }
    public string? UserId { get; init; }
    public string? AffectedResource { get; init; }
    public string? RemediationAction { get; init; }
    public bool AutoRemediated { get; init; }
    public DateTime OccurredAt { get; init; } = DateTime.UtcNow;
}

public enum IncidentSeverity { Info, Warning, High, Critical }

public sealed class IncidentNotifier : IIncidentNotifier
{
    private readonly IdentityServerOptions _options;
    private readonly IAuditStore _auditStore;
    private readonly ConcurrentQueue<SecurityIncident> _recentIncidents = new();
    private readonly ConcurrentBag<string> _webhookUrls = new();
    private static readonly HttpClient _http = new() { Timeout = TimeSpan.FromSeconds(10) };

    private const int MaxRecentIncidents = 100;

    public IncidentNotifier(IdentityServerOptions options, IAuditStore auditStore)
    {
        _options = options;
        _auditStore = auditStore;
    }

    public async Task NotifyAsync(SecurityIncident incident, CancellationToken ct = default)
    {
        // Store in memory
        _recentIncidents.Enqueue(incident);
        while (_recentIncidents.Count > MaxRecentIncidents)
            _recentIncidents.TryDequeue(out _);

        // Audit log (Merkle-chained)
        try
        {
            await _auditStore.AppendAsync(new Models.AuditEntry
            {
                EventType = $"incident:{incident.Type}",
                SubjectId = incident.UserId,
                ClientId = incident.ClientId,
                IpAddress = incident.SourceIp,
                Success = false,
                Details = JsonSerializer.Serialize(new
                {
                    incident.Id,
                    incident.Severity,
                    incident.Title,
                    incident.Description,
                    incident.AffectedResource,
                    incident.RemediationAction,
                    incident.AutoRemediated
                })
            }, ct);
        }
        catch { /* audit must not break incident flow */ }

        // Console alert for Critical/High
        if (incident.Severity >= IncidentSeverity.High)
        {
            Console.ForegroundColor = incident.Severity == IncidentSeverity.Critical
                ? ConsoleColor.Red : ConsoleColor.Yellow;
            Console.WriteLine($"🚨 [{incident.Severity}] {incident.Title}: {incident.Description}");
            if (incident.RemediationAction != null)
                Console.WriteLine($"   ↳ Remediation: {incident.RemediationAction}");
            Console.ResetColor();
        }

        // Fire webhooks (best-effort, non-blocking)
        foreach (var url in _webhookUrls)
        {
            _ = FireWebhookAsync(url, incident);
        }
    }

    public IReadOnlyList<SecurityIncident> GetRecentIncidents()
        => _recentIncidents.ToArray();

    public void RegisterWebhook(string url) => _webhookUrls.Add(url);

    public IReadOnlyList<string> GetWebhooks() => _webhookUrls.ToArray();

    private static async Task FireWebhookAsync(string url, SecurityIncident incident)
    {
        try
        {
            var payload = JsonSerializer.Serialize(new
            {
                event_type = "security_incident",
                incident = new
                {
                    incident.Id,
                    incident.Type,
                    severity = incident.Severity.ToString(),
                    incident.Title,
                    incident.Description,
                    incident.SourceIp,
                    incident.ClientId,
                    incident.UserId,
                    incident.AffectedResource,
                    incident.RemediationAction,
                    incident.AutoRemediated,
                    incident.OccurredAt
                }
            });

            using var content = new StringContent(payload, Encoding.UTF8, "application/json");
            await _http.PostAsync(url, content);
        }
        catch
        {
            // Webhook delivery is best-effort — never crash the server
        }
    }
}
