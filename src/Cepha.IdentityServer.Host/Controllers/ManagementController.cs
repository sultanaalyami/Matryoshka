using Cepha.IdentityServer.Security;
using Cepha.IdentityServer.Services;
using Cepha.IdentityServer.Stores;
using Cepha.IdentityServer.Controllers;
using Microsoft.AspNetCore.Mvc;

namespace Cepha.IdentityServer.Host.Controllers;

/// <summary>
/// ASP.NET Core adapter for admin/management endpoints.
/// </summary>
[ApiController]
public class ManagementController : ControllerBase
{
    private readonly ICertificateAuthority _cert;
    private readonly IClientStore _clients;
    private readonly IAuditStore _audit;
    private readonly IPostQuantumKeyExchange _pqc;
    private readonly IThreatDetectionService _threats;
    private readonly ISecurityScanner _scanner;
    private readonly IIncidentNotifier _incident;

    public ManagementController(
        ICertificateAuthority cert, IClientStore clients, IAuditStore audit,
        IPostQuantumKeyExchange pqc, IThreatDetectionService threats, ISecurityScanner scanner,
        IIncidentNotifier incident)
    {
        _cert = cert;
        _clients = clients;
        _audit = audit;
        _pqc = pqc;
        _threats = threats;
        _scanner = scanner;
        _incident = incident;
    }

    [HttpGet("/admin/clients")]
    public async Task<IActionResult> ListClients()
    {
        var clients = await _clients.GetAllActiveAsync();
        return Ok(clients.Select(c => new
        {
            c.ClientId, c.ClientName, c.ClientType,
            c.AllowedScopes, c.AllowedGrantTypes, c.RequirePkce,
            c.IsActive, c.CreatedAt,
        }));
    }

    [HttpPost("/admin/clients")]
    public async Task<IActionResult> CreateClient([FromBody] CreateClientRequest request)
    {
        // Auto-generate secret if not provided
        var plainSecret = request.ClientSecret ?? Convert.ToBase64String(
            System.Security.Cryptography.RandomNumberGenerator.GetBytes(48));

        var client = new Cepha.IdentityServer.Models.OAuthClient
        {
            ClientId = request.ClientId ?? Guid.NewGuid().ToString("N"),
            ClientSecretHash = Cepha.IdentityServer.Stores.EfClientStore.HashClientSecret(plainSecret),
            ClientName = request.ClientName,
            Description = request.Description,
            RedirectUris = request.RedirectUris,
            AllowedScopes = request.AllowedScopes ?? "openid profile",
            AllowedGrantTypes = request.AllowedGrantTypes ?? "authorization_code",
            ClientType = request.ClientType,
            RequirePkce = request.RequirePkce,
            AccessTokenLifetimeSeconds = request.AccessTokenLifetimeSeconds,
            RefreshTokenLifetimeSeconds = request.RefreshTokenLifetimeSeconds,
            AllowedCorsOrigins = request.AllowedCorsOrigins,
        };

        await _clients.CreateAsync(client);
        await _audit.AppendAsync(new Cepha.IdentityServer.Models.AuditEntry
        {
            EventType = "client_created", ClientId = client.ClientId,
            Success = true, Details = $"name={client.ClientName} type={client.ClientType}"
        });

        return Ok(new { clientId = client.ClientId, clientSecret = plainSecret });
    }

    [HttpDelete("/admin/clients/{clientId}")]
    public async Task<IActionResult> DeleteClient(string clientId)
    {
        await _clients.DeleteAsync(clientId);
        return Ok();
    }

    [HttpPost("/admin/certificates")]
    public async Task<IActionResult> IssueCertificate([FromBody] Cepha.IdentityServer.Controllers.CertificateRequest request)
    {
        var cert = await _cert.IssueCertificateAsync(new Cepha.IdentityServer.Security.CertificateRequest
        {
            SubjectName = request.SubjectName, IssuedTo = request.IssuedTo,
            CertificateType = request.CertificateType, Permissions = request.Permissions,
            LifetimeDays = request.LifetimeDays,
        });
        return Ok(new
        {
            certificateId = cert.CertificateId, subjectName = cert.SubjectName,
            type = cert.CertificateType, merkleRootHash = cert.MerkleRootHash, expiresAt = cert.ExpiresAt,
        });
    }

    [HttpGet("/admin/certificates/{certificateId}/validate")]
    public async Task<IActionResult> ValidateCertificate(string certificateId)
    {
        var r = await _cert.ValidateCertificateAsync(certificateId);
        return Ok(new { isValid = r.IsValid, reason = r.Reason, merkleProofValid = r.MerkleProofValid });
    }

    [HttpPost("/admin/certificates/{certificateId}/revoke")]
    public async Task<IActionResult> RevokeCertificate(string certificateId, [FromBody] RevokeRequest request)
    {
        await _cert.RevokeCertificateAsync(certificateId, request.Reason);
        return Ok();
    }

    [HttpGet("/admin/merkle-root")]
    public async Task<IActionResult> GetMerkleRoot()
        => Ok(new { rootHash = await _cert.GetMerkleRootHashAsync() });

    [HttpGet("/admin/audit")]
    public async Task<IActionResult> GetAuditLog(int count = 50)
        => Ok(await _audit.GetRecentAsync(count));

    [HttpGet("/admin/audit/verify")]
    public async Task<IActionResult> VerifyAuditIntegrity()
        => Ok(new { chainIntegrity = await _audit.VerifyChainIntegrityAsync() });

    /// <summary>
    /// Security posture report — PQC status, crypto compliance, FIPS standards.
    /// </summary>
    [HttpGet("/admin/security-report")]
    public IActionResult GetSecurityReport()
        => Ok(_pqc.GetSecurityReport());

    /// <summary>
    /// Generate ML-KEM-768 key pair for post-quantum key exchange.
    /// </summary>
    [HttpPost("/admin/pqc/keygen")]
    public IActionResult GeneratePqcKeyPair()
    {
        var keyPair = _pqc.GenerateKeyPair();
        if (keyPair == null)
            return BadRequest(new { error = "Post-quantum cryptography not available on this platform" });

        return Ok(new
        {
            algorithm = "ML-KEM-768",
            fips = "FIPS 203",
            publicKeyBase64 = Convert.ToBase64String(keyPair.PublicKey),
            publicKeySize = keyPair.PublicKey.Length,
            privateKeySize = keyPair.PrivateKey.Length,
        });
    }

    /// <summary>
    /// Full security scan with scored report (0-100) — crypto, config, runtime, dependencies.
    /// </summary>
    [HttpGet("/admin/security-scan")]
    public async Task<IActionResult> RunSecurityScan()
        => Ok(await _scanner.RunScanAsync());

    /// <summary>
    /// Real-time threat detection metrics — active blocks, failure rates, recent threats.
    /// </summary>
    [HttpGet("/admin/threats")]
    public IActionResult GetThreatMetrics()
        => Ok(_threats.GetMetrics());

    /// <summary>
    /// Active security blocks (IPs, clients, users currently blocked).
    /// </summary>
    [HttpGet("/admin/threats/blocks")]
    public IActionResult GetActiveBlocks()
        => Ok(_threats.GetActiveBlocks());

    /// <summary>
    /// Manually unblock an identifier (e.g., "ip:192.168.1.1").
    /// </summary>
    [HttpDelete("/admin/threats/blocks/{identifier}")]
    public IActionResult Unblock(string identifier)
    {
        _threats.Unblock(Uri.UnescapeDataString(identifier));
        return Ok(new { unblocked = identifier });
    }

    /// <summary>
    /// Get recent security incidents (Merkle tampering, brute force escalation, etc.).
    /// </summary>
    [HttpGet("/admin/incidents")]
    public IActionResult GetIncidents()
        => Ok(_incident.GetRecentIncidents());

    /// <summary>
    /// Register a webhook URL for incident notifications.
    /// </summary>
    [HttpPost("/admin/webhooks")]
    public IActionResult RegisterWebhook([FromBody] WebhookRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Url) || !Uri.TryCreate(request.Url, UriKind.Absolute, out _))
            return BadRequest(new { error = "Invalid webhook URL" });

        _incident.RegisterWebhook(request.Url);
        return Ok(new { registered = request.Url, total = _incident.GetWebhooks().Count });
    }

    /// <summary>
    /// List registered webhook URLs.
    /// </summary>
    [HttpGet("/admin/webhooks")]
    public IActionResult GetWebhooks()
        => Ok(new { webhooks = _incident.GetWebhooks(), count = _incident.GetWebhooks().Count });
}

public class WebhookRequest
{
    public required string Url { get; set; }
}
