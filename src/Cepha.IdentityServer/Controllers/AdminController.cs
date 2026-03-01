using Cepha.IdentityServer.Security;
using Cepha.IdentityServer.Services;
using Cepha.IdentityServer.Stores;
using WasmMvcRuntime.Abstractions;

namespace Cepha.IdentityServer.Controllers;

/// <summary>
/// Admin/API controller for certificate management, client management, and audit.
/// </summary>
public class AdminController : Controller
{
    private readonly ICertificateAuthority _certAuthority;
    private readonly IClientStore _clientStore;
    private readonly IAuditStore _auditStore;

    public AdminController(
        ICertificateAuthority certAuthority,
        IClientStore clientStore,
        IAuditStore auditStore)
    {
        _certAuthority = certAuthority;
        _clientStore = clientStore;
        _auditStore = auditStore;
    }

    // ─── Client Management ──────────────────────────────────────────

    [HttpGet("/admin/clients")]
    public async Task<IActionResult> ListClients()
    {
        var clients = await _clientStore.GetAllActiveAsync();
        return Json(clients.Select(c => new
        {
            c.ClientId,
            c.ClientName,
            c.ClientType,
            c.AllowedScopes,
            c.AllowedGrantTypes,
            c.RequirePkce,
            c.IsActive,
            c.CreatedAt,
        }));
    }

    [HttpPost("/admin/clients")]
    [IgnoreAntiforgeryToken]
    public async Task<IActionResult> CreateClient([FromBody] CreateClientRequest request)
    {
        var client = new Models.OAuthClient
        {
            ClientId = request.ClientId ?? Guid.NewGuid().ToString("N"),
            ClientSecretHash = request.ClientSecret != null
                ? EfClientStore.HashSecret(request.ClientSecret)
                : "",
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

        await _clientStore.CreateAsync(client);

        await _auditStore.AppendAsync(new Models.AuditEntry
        {
            EventType = "client_created",
            ClientId = client.ClientId,
            Success = true,
            Details = $"name={client.ClientName} type={client.ClientType}"
        });

        return Json(new
        {
            clientId = client.ClientId,
            clientSecret = request.ClientSecret, // Return plaintext only on creation
        });
    }

    [HttpDelete("/admin/clients/{clientId}")]
    [IgnoreAntiforgeryToken]
    public async Task<IActionResult> DeleteClient(string clientId)
    {
        await _clientStore.DeleteAsync(clientId);
        return Ok();
    }

    // ─── Certificate Authority ──────────────────────────────────────

    [HttpPost("/admin/certificates")]
    [IgnoreAntiforgeryToken]
    public async Task<IActionResult> IssueCertificate([FromBody] CertificateRequest request)
    {
        var cert = await _certAuthority.IssueCertificateAsync(
            new Security.CertificateRequest
            {
                SubjectName = request.SubjectName,
                IssuedTo = request.IssuedTo,
                CertificateType = request.CertificateType,
                Permissions = request.Permissions,
                LifetimeDays = request.LifetimeDays,
            });

        return Json(new
        {
            certificateId = cert.CertificateId,
            subjectName = cert.SubjectName,
            type = cert.CertificateType,
            merkleRootHash = cert.MerkleRootHash,
            expiresAt = cert.ExpiresAt,
        });
    }

    [HttpGet("/admin/certificates/{certificateId}/validate")]
    public async Task<IActionResult> ValidateCertificate(string certificateId)
    {
        var result = await _certAuthority.ValidateCertificateAsync(certificateId);
        return Json(new
        {
            isValid = result.IsValid,
            reason = result.Reason,
            merkleProofValid = result.MerkleProofValid,
        });
    }

    [HttpPost("/admin/certificates/{certificateId}/revoke")]
    [IgnoreAntiforgeryToken]
    public async Task<IActionResult> RevokeCertificate(string certificateId, [FromBody] RevokeRequest request)
    {
        await _certAuthority.RevokeCertificateAsync(certificateId, request.Reason);
        return Ok();
    }

    [HttpGet("/admin/merkle-root")]
    public async Task<IActionResult> GetMerkleRoot()
    {
        var rootHash = await _certAuthority.GetMerkleRootHashAsync();
        return Json(new { rootHash });
    }

    // ─── Audit Log ──────────────────────────────────────────────────

    [HttpGet("/admin/audit")]
    public async Task<IActionResult> GetAuditLog(int count = 50)
    {
        var entries = await _auditStore.GetRecentAsync(count);
        return Json(entries);
    }

    [HttpGet("/admin/audit/verify")]
    public async Task<IActionResult> VerifyAuditIntegrity()
    {
        var isValid = await _auditStore.VerifyChainIntegrityAsync();
        return Json(new { chainIntegrity = isValid });
    }
}

// ─── Request Models ─────────────────────────────────────────────────

public class CreateClientRequest
{
    public string? ClientId { get; set; }
    public string? ClientSecret { get; set; }
    public required string ClientName { get; set; }
    public string? Description { get; set; }
    public required string RedirectUris { get; set; }
    public string? AllowedScopes { get; set; }
    public string? AllowedGrantTypes { get; set; }
    public Models.ClientType ClientType { get; set; } = Models.ClientType.Public;
    public bool RequirePkce { get; set; } = true;
    public int AccessTokenLifetimeSeconds { get; set; } = 3600;
    public int RefreshTokenLifetimeSeconds { get; set; } = 2_592_000;
    public string? AllowedCorsOrigins { get; set; }
}

public class CertificateRequest
{
    public required string SubjectName { get; set; }
    public required string IssuedTo { get; set; }
    public required string CertificateType { get; set; }
    public string? Permissions { get; set; }
    public int LifetimeDays { get; set; } = 365;
}

public class RevokeRequest
{
    public required string Reason { get; set; }
}
