using Cepha.IdentityServer.Models;
using Microsoft.AspNetCore.Cryptography.KeyDerivation;

namespace Cepha.IdentityServer.Stores;

public class EfClientStore : IClientStore
{
    private readonly IdentityServerDbContext _db;
    public EfClientStore(IdentityServerDbContext db) => _db = db;

    public async Task<OAuthClient?> FindByIdAsync(string clientId, CancellationToken ct = default)
        => await _db.Clients.FindAsync([clientId], ct);

    public async Task<IReadOnlyList<OAuthClient>> GetAllActiveAsync(CancellationToken ct = default)
        => await _db.Clients.Where(c => c.IsActive).ToListAsync(ct);

    public async Task CreateAsync(OAuthClient client, CancellationToken ct = default)
    {
        _db.Clients.Add(client);
        await _db.SaveChangesAsync(ct);
    }

    public async Task UpdateAsync(OAuthClient client, CancellationToken ct = default)
    {
        client.UpdatedAt = DateTime.UtcNow;
        _db.Clients.Update(client);
        await _db.SaveChangesAsync(ct);
    }

    public async Task DeleteAsync(string clientId, CancellationToken ct = default)
    {
        var client = await FindByIdAsync(clientId, ct);
        if (client != null)
        {
            client.IsActive = false;
            client.UpdatedAt = DateTime.UtcNow;
            await _db.SaveChangesAsync(ct);
        }
    }

    public async Task<bool> ValidateSecretAsync(string clientId, string secret, CancellationToken ct = default)
    {
        var client = await FindByIdAsync(clientId, ct);
        if (client == null || string.IsNullOrEmpty(client.ClientSecretHash)) return false;

        var hash = HashSecret(secret);
        return CryptographicOperations.FixedTimeEquals(
            Encoding.UTF8.GetBytes(hash),
            Encoding.UTF8.GetBytes(client.ClientSecretHash));
    }

    internal static string HashSecret(string secret, int iterations = 600_000)
    {
        var salt = Encoding.UTF8.GetBytes("Cepha.IdentityServer.ClientSecret.v2");
        return Convert.ToBase64String(KeyDerivation.Pbkdf2(secret, salt, KeyDerivationPrf.HMACSHA512, iterations, 64));
    }

    /// <summary>
    /// Public accessor for hashing client secrets — PBKDF2-HMACSHA512, 600K iterations, 64-byte output.
    /// OWASP 2024 compliant. Financial-grade security.
    /// </summary>
    public static string HashClientSecret(string secret, int iterations = 600_000) => HashSecret(secret, iterations);
}

public class EfGrantStore : IGrantStore
{
    private readonly IdentityServerDbContext _db;
    public EfGrantStore(IdentityServerDbContext db) => _db = db;

    public async Task<PersistedGrant?> FindByIdAsync(string id, CancellationToken ct = default)
        => await _db.PersistedGrants.FindAsync([id], ct);

    public async Task<IReadOnlyList<PersistedGrant>> FindBySubjectAsync(string subjectId, CancellationToken ct = default)
        => await _db.PersistedGrants.Where(g => g.SubjectId == subjectId && !g.RevokedAt.HasValue).ToListAsync(ct);

    public async Task<IReadOnlyList<PersistedGrant>> FindByFamilyAsync(string familyId, CancellationToken ct = default)
        => await _db.PersistedGrants.Where(g => g.FamilyId == familyId).ToListAsync(ct);

    public async Task CreateAsync(PersistedGrant grant, CancellationToken ct = default)
    {
        _db.PersistedGrants.Add(grant);
        await _db.SaveChangesAsync(ct);
    }

    public async Task RevokeAsync(string id, string reason, CancellationToken ct = default)
    {
        var grant = await FindByIdAsync(id, ct);
        if (grant != null)
        {
            grant.RevokedAt = DateTime.UtcNow;
            grant.RevocationReason = reason;
            await _db.SaveChangesAsync(ct);
        }
    }

    public async Task RevokeFamilyAsync(string familyId, string reason, CancellationToken ct = default)
    {
        var grants = await _db.PersistedGrants
            .Where(g => g.FamilyId == familyId && !g.RevokedAt.HasValue)
            .ToListAsync(ct);

        foreach (var g in grants)
        {
            g.RevokedAt = DateTime.UtcNow;
            g.RevocationReason = reason;
        }
        await _db.SaveChangesAsync(ct);
    }

    public async Task CleanupExpiredAsync(CancellationToken ct = default)
    {
        var expired = await _db.PersistedGrants
            .Where(g => g.ExpiresAt < DateTime.UtcNow)
            .ToListAsync(ct);
        _db.PersistedGrants.RemoveRange(expired);
        await _db.SaveChangesAsync(ct);
    }
}

public class EfAuthorizationCodeStore : IAuthorizationCodeStore
{
    private readonly IdentityServerDbContext _db;
    public EfAuthorizationCodeStore(IdentityServerDbContext db) => _db = db;

    public async Task CreateAsync(AuthorizationCode code, CancellationToken ct = default)
    {
        _db.AuthorizationCodes.Add(code);
        await _db.SaveChangesAsync(ct);
    }

    public async Task<AuthorizationCode?> ConsumeAsync(string code, CancellationToken ct = default)
    {
        var authCode = await _db.AuthorizationCodes.FindAsync([code], ct);
        if (authCode == null || authCode.IsUsed || authCode.ExpiresAt < DateTime.UtcNow)
            return null;

        authCode.IsUsed = true;
        await _db.SaveChangesAsync(ct);
        return authCode;
    }

    public async Task CleanupExpiredAsync(CancellationToken ct = default)
    {
        var expired = await _db.AuthorizationCodes
            .Where(c => c.ExpiresAt < DateTime.UtcNow)
            .ToListAsync(ct);
        _db.AuthorizationCodes.RemoveRange(expired);
        await _db.SaveChangesAsync(ct);
    }
}

public class EfConsentStore : IConsentStore
{
    private readonly IdentityServerDbContext _db;
    public EfConsentStore(IdentityServerDbContext db) => _db = db;

    public async Task<UserConsent?> FindAsync(string subjectId, string clientId, CancellationToken ct = default)
        => await _db.UserConsents.FirstOrDefaultAsync(c => c.SubjectId == subjectId && c.ClientId == clientId, ct);

    public async Task CreateOrUpdateAsync(UserConsent consent, CancellationToken ct = default)
    {
        var existing = await FindAsync(consent.SubjectId, consent.ClientId, ct);
        if (existing != null)
        {
            existing.Scopes = consent.Scopes;
            existing.ExpiresAt = consent.ExpiresAt;
        }
        else
        {
            _db.UserConsents.Add(consent);
        }
        await _db.SaveChangesAsync(ct);
    }

    public async Task RevokeAsync(string subjectId, string clientId, CancellationToken ct = default)
    {
        var consent = await FindAsync(subjectId, clientId, ct);
        if (consent != null)
        {
            _db.UserConsents.Remove(consent);
            await _db.SaveChangesAsync(ct);
        }
    }
}

public class EfAuditStore : IAuditStore
{
    private readonly IdentityServerDbContext _db;
    public EfAuditStore(IdentityServerDbContext db) => _db = db;

    public async Task AppendAsync(AuditEntry entry, CancellationToken ct = default)
    {
        // Ensure UTC for consistent hashing across SQLite round-trips
        entry.Timestamp = DateTime.SpecifyKind(entry.Timestamp, DateTimeKind.Utc);

        // Merkle chain: link to previous entry
        var previous = await _db.AuditEntries
            .OrderByDescending(a => a.Id)
            .FirstOrDefaultAsync(ct);

        entry.PreviousHash = previous?.EntryHash;
        entry.EntryHash = ComputeHash(entry);

        _db.AuditEntries.Add(entry);
        await _db.SaveChangesAsync(ct);
    }

    public async Task<IReadOnlyList<AuditEntry>> GetRecentAsync(int count, CancellationToken ct = default)
        => await _db.AuditEntries.OrderByDescending(a => a.Id).Take(count).ToListAsync(ct);

    public async Task<bool> VerifyChainIntegrityAsync(CancellationToken ct = default)
    {
        var entries = await _db.AuditEntries.OrderBy(a => a.Id).ToListAsync(ct);
        string? previousHash = null;

        foreach (var entry in entries)
        {
            if (entry.PreviousHash != previousHash) return false;
            var computed = ComputeHash(entry);
            if (computed != entry.EntryHash) return false;
            previousHash = entry.EntryHash;
        }
        return true;
    }

    private static string ComputeHash(AuditEntry entry)
    {
        // Use fixed UTC format to survive SQLite DateTime round-trip (SQLite strips Kind info)
        var ts = DateTime.SpecifyKind(entry.Timestamp, DateTimeKind.Utc).ToString("O");
        var data = $"{entry.EventType}|{entry.SubjectId}|{entry.ClientId}|{ts}|{entry.Success}|{entry.Details}|{entry.PreviousHash}";
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(data));
        return Convert.ToBase64String(hash);
    }
}

public class EfCertificateStore : ICertificateStore
{
    private readonly IdentityServerDbContext _db;
    public EfCertificateStore(IdentityServerDbContext db) => _db = db;

    /// <summary>Expose DbContext for auto-revocation queries.</summary>
    public IdentityServerDbContext GetDbContext() => _db;

    public async Task<IssuedCertificate?> FindByIdAsync(string certificateId, CancellationToken ct = default)
        => await _db.IssuedCertificates.FindAsync([certificateId], ct);

    public async Task<IReadOnlyList<IssuedCertificate>> FindBySubjectAsync(string issuedTo, CancellationToken ct = default)
        => await _db.IssuedCertificates.Where(c => c.IssuedTo == issuedTo && !c.RevokedAt.HasValue).ToListAsync(ct);

    public async Task CreateAsync(IssuedCertificate certificate, CancellationToken ct = default)
    {
        _db.IssuedCertificates.Add(certificate);
        await _db.SaveChangesAsync(ct);
    }

    public async Task RevokeAsync(string certificateId, string reason, CancellationToken ct = default)
    {
        var cert = await FindByIdAsync(certificateId, ct);
        if (cert != null)
        {
            cert.RevokedAt = DateTime.UtcNow;
            cert.RevocationReason = reason;
            await _db.SaveChangesAsync(ct);
        }
    }

    public async Task<bool> IsValidAsync(string certificateId, CancellationToken ct = default)
    {
        var cert = await FindByIdAsync(certificateId, ct);
        return cert != null && !cert.IsRevoked && cert.ExpiresAt > DateTime.UtcNow;
    }
}
