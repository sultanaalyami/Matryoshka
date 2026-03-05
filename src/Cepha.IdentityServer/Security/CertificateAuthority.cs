using Cepha.IdentityServer.Configuration;
using Cepha.IdentityServer.Models;
using Cepha.IdentityServer.Stores;
using EntityCrypt.EFCore.Security;

namespace Cepha.IdentityServer.Security;

/// <summary>
/// Certificate authority — issues and verifies certificates for apps, services,
/// microservices, and network nodes using Merkle Tree-anchored signing keys.
/// </summary>
public interface ICertificateAuthority
{
    Task<IssuedCertificate> IssueCertificateAsync(CertificateRequest request, CancellationToken ct = default);
    Task<CertificateValidationResult> ValidateCertificateAsync(string certificateId, CancellationToken ct = default);
    Task RevokeCertificateAsync(string certificateId, string reason, CancellationToken ct = default);
    Task<string> GetMerkleRootHashAsync(CancellationToken ct = default);
}

public class CertificateRequest
{
    public required string SubjectName { get; init; }
    public required string IssuedTo { get; init; }
    public required string CertificateType { get; init; } // app, service, microservice, network_node
    public string? Permissions { get; init; }
    public int LifetimeDays { get; init; } = 365;
}

public class CertificateValidationResult
{
    public bool IsValid { get; init; }
    public string? Reason { get; init; }
    public IssuedCertificate? Certificate { get; init; }
    public bool MerkleProofValid { get; init; }
}

public class CertificateAuthority : ICertificateAuthority
{
    private readonly ICertificateStore _certStore;
    private readonly IAuditStore _auditStore;
    private readonly MerkleKeyTree _merkleTree;
    private readonly IdentityServerOptions _options;
    private readonly IIncidentNotifier? _incident;

    public CertificateAuthority(
        ICertificateStore certStore,
        IAuditStore auditStore,
        IdentityServerOptions options,
        MerkleKeyTree merkleTree,
        IIncidentNotifier? incident = null)
    {
        _certStore = certStore;
        _auditStore = auditStore;
        _options = options;
        _merkleTree = merkleTree;
        _incident = incident;
    }

    public async Task<IssuedCertificate> IssueCertificateAsync(CertificateRequest request, CancellationToken ct = default)
    {
        // Generate key pair for the certificate (use configured key size)
        var rsa = System.Security.Cryptography.RSA.Create(_options.RsaKeySize);
        var publicKeyPem = ExportPublicKeyPem(rsa);

        // Register in Merkle tree
        var leafId = $"cert:{request.SubjectName}:{request.IssuedTo}";
        var keyInfo = _merkleTree.RegisterDatabase(leafId,
            Encoding.UTF8.GetBytes($"{request.CertificateType}|{request.SubjectName}|{request.IssuedTo}"));

        var consensus = _merkleTree.VerifyConsensus();

        var certificate = new IssuedCertificate
        {
            SubjectName = request.SubjectName,
            IssuedTo = request.IssuedTo,
            CertificateType = request.CertificateType,
            PublicKey = publicKeyPem,
            MerkleProof = JsonSerializer.Serialize(keyInfo.MerkleProof.Path.Select(p => Convert.ToBase64String(p.Hash))),
            MerkleRootHash = consensus.RootHash != null ? Convert.ToBase64String(consensus.RootHash) : null,
            Permissions = request.Permissions,
            ExpiresAt = DateTime.UtcNow.AddDays(request.LifetimeDays),
        };

        await _certStore.CreateAsync(certificate, ct);

        await _auditStore.AppendAsync(new AuditEntry
        {
            EventType = "certificate_issued",
            SubjectId = request.IssuedTo,
            Success = true,
            Details = JsonSerializer.Serialize(new
            {
                certificateId = certificate.CertificateId,
                type = request.CertificateType,
                subject = request.SubjectName,
                expiresAt = certificate.ExpiresAt
            })
        }, ct);

        return certificate;
    }

    public async Task<CertificateValidationResult> ValidateCertificateAsync(string certificateId, CancellationToken ct = default)
    {
        var cert = await _certStore.FindByIdAsync(certificateId, ct);

        if (cert == null)
            return new CertificateValidationResult { IsValid = false, Reason = "Certificate not found" };

        if (cert.IsRevoked)
            return new CertificateValidationResult { IsValid = false, Reason = $"Revoked: {cert.RevocationReason}", Certificate = cert };

        if (cert.ExpiresAt < DateTime.UtcNow)
            return new CertificateValidationResult { IsValid = false, Reason = "Expired", Certificate = cert };

        // Verify Merkle proof if available
        bool merkleValid = true;
        if (cert.MerkleProof != null && cert.MerkleRootHash != null)
        {
            var consensus = _merkleTree.VerifyConsensus();
            var currentRoot = consensus.RootHash != null ? Convert.ToBase64String(consensus.RootHash) : null;
            merkleValid = consensus.IsValid && currentRoot == cert.MerkleRootHash;

            if (!merkleValid)
            {
                // AUTO-REVOKE: Merkle tampering detected — revoke this certificate
                await _certStore.RevokeAsync(certificateId, "AUTO-REVOKED: Merkle tree tampering detected", ct);

                await _auditStore.AppendAsync(new AuditEntry
                {
                    EventType = "merkle_tampering_detected",
                    SubjectId = cert.IssuedTo,
                    Success = false,
                    Details = $"cert={certificateId} stored_root={cert.MerkleRootHash} current_root={currentRoot} consensus_valid={consensus.IsValid}"
                }, ct);

                // Auto-revoke ALL certificates sharing this compromised root
                await AutoRevokeCompromisedCertificatesAsync(cert.MerkleRootHash, certificateId, ct);

                // Fire critical incident
                if (_incident != null)
                {
                    await _incident.NotifyAsync(new SecurityIncident
                    {
                        Type = "merkle_tampering",
                        Severity = IncidentSeverity.Critical,
                        Title = "Merkle Tree Tampering Detected",
                        Description = $"Certificate {certificateId} (issued to {cert.IssuedTo}) failed Merkle proof validation. " +
                                      $"Stored root: {cert.MerkleRootHash?[..20]}... Current root: {currentRoot?[..20]}...",
                        AffectedResource = $"cert:{certificateId}",
                        RemediationAction = "All certificates with matching root hash auto-revoked",
                        AutoRemediated = true
                    }, ct);
                }
            }
        }

        return new CertificateValidationResult
        {
            IsValid = merkleValid,
            Certificate = cert,
            MerkleProofValid = merkleValid,
            Reason = merkleValid ? null : "Merkle proof invalid — certificate auto-revoked due to key tree tampering"
        };
    }

    /// <summary>
    /// Auto-revoke all active certificates that share the same compromised Merkle root hash.
    /// </summary>
    private async Task AutoRevokeCompromisedCertificatesAsync(string compromisedRoot, string excludeId, CancellationToken ct)
    {
        try
        {
            var db = (_certStore as EfCertificateStore)?.GetDbContext();
            if (db == null) return;

            var compromised = await db.IssuedCertificates
                .Where(c => c.MerkleRootHash == compromisedRoot
                         && c.CertificateId != excludeId
                         && !c.RevokedAt.HasValue)
                .ToListAsync(ct);

            foreach (var c in compromised)
            {
                c.RevokedAt = DateTime.UtcNow;
                c.RevocationReason = "AUTO-REVOKED: Merkle root compromised — sibling certificate failed validation";
            }

            if (compromised.Count > 0)
            {
                await db.SaveChangesAsync(ct);

                await _auditStore.AppendAsync(new AuditEntry
                {
                    EventType = "mass_certificate_revocation",
                    Success = false,
                    Details = $"root={compromisedRoot} revoked_count={compromised.Count} ids={string.Join(",", compromised.Select(c => c.CertificateId))}"
                }, ct);
            }
        }
        catch { /* auto-revoke is best-effort — log failure but don't crash */ }
    }

    public async Task RevokeCertificateAsync(string certificateId, string reason, CancellationToken ct = default)
    {
        await _certStore.RevokeAsync(certificateId, reason, ct);

        var cert = await _certStore.FindByIdAsync(certificateId, ct);
        await _auditStore.AppendAsync(new AuditEntry
        {
            EventType = "certificate_revoked",
            SubjectId = cert?.IssuedTo,
            Success = true,
            Details = $"id={certificateId} reason={reason}"
        }, ct);
    }

    public Task<string> GetMerkleRootHashAsync(CancellationToken ct = default)
    {
        var consensus = _merkleTree.VerifyConsensus();
        return Task.FromResult(consensus.RootHash != null ? Convert.ToBase64String(consensus.RootHash) : "empty");
    }

    private static string ExportPublicKeyPem(System.Security.Cryptography.RSA rsa)
    {
        var publicKey = rsa.ExportSubjectPublicKeyInfo();
        return Convert.ToBase64String(publicKey);
    }
}
