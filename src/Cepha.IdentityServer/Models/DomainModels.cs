using EntityCrypt.EFCore.Attributes;

namespace Cepha.IdentityServer.Models;

/// <summary>
/// OAuth2/OIDC client application registration.
/// </summary>
public class OAuthClient
{
    [Key]
    public string ClientId { get; set; } = default!;

    [Encrypted]
    public string ClientSecretHash { get; set; } = default!;

    [Required]
    public string ClientName { get; set; } = default!;

    public string? Description { get; set; }

    public string? LogoUri { get; set; }

    /// <summary>
    /// Space-delimited redirect URIs.
    /// </summary>
    [Required]
    public string RedirectUris { get; set; } = default!;

    /// <summary>
    /// Space-delimited post-logout redirect URIs.
    /// </summary>
    public string? PostLogoutRedirectUris { get; set; }

    /// <summary>
    /// Space-delimited allowed scopes.
    /// </summary>
    [Required]
    public string AllowedScopes { get; set; } = "openid profile";

    /// <summary>
    /// Space-delimited allowed grant types: authorization_code, client_credentials, refresh_token.
    /// </summary>
    [Required]
    public string AllowedGrantTypes { get; set; } = "authorization_code";

    /// <summary>
    /// Client type: public (SPA, mobile) or confidential (server).
    /// </summary>
    public ClientType ClientType { get; set; } = ClientType.Public;

    /// <summary>
    /// Require PKCE for authorization code flow (mandatory for public clients).
    /// </summary>
    public bool RequirePkce { get; set; } = true;

    /// <summary>
    /// Access token lifetime in seconds (default 1 hour).
    /// </summary>
    public int AccessTokenLifetimeSeconds { get; set; } = 3600;

    /// <summary>
    /// Refresh token lifetime in seconds (default 30 days).
    /// </summary>
    public int RefreshTokenLifetimeSeconds { get; set; } = 2_592_000;

    /// <summary>
    /// Enable refresh token rotation (old token revoked on each use).
    /// </summary>
    public bool RotateRefreshTokens { get; set; } = true;

    /// <summary>
    /// Allowed CORS origins for this client (space-delimited).
    /// </summary>
    public string? AllowedCorsOrigins { get; set; }

    /// <summary>
    /// Merkle leaf hash — derived signing key anchor for this client.
    /// </summary>
    [Encrypted]
    public string? MerkleLeafHash { get; set; }

    public bool IsActive { get; set; } = true;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? UpdatedAt { get; set; }
}

public enum ClientType
{
    Public = 0,
    Confidential = 1,
    Service = 2
}

/// <summary>
/// OAuth2 scope definition.
/// </summary>
public class OAuthScope
{
    [Key]
    public string Name { get; set; } = default!;

    public string DisplayName { get; set; } = default!;

    public string? Description { get; set; }

    /// <summary>
    /// Space-delimited claim types included when this scope is granted.
    /// </summary>
    public string ClaimTypes { get; set; } = "";

    /// <summary>
    /// Whether user consent is required for this scope.
    /// </summary>
    public bool RequireConsent { get; set; } = true;

    /// <summary>
    /// Standard (openid, profile, email) vs custom scopes.
    /// </summary>
    public bool IsStandard { get; set; }

    public bool IsActive { get; set; } = true;
}

/// <summary>
/// OAuth2 authorization code (short-lived, single-use).
/// </summary>
public class AuthorizationCode
{
    [Key]
    public string Code { get; set; } = default!;

    [Required]
    public string ClientId { get; set; } = default!;

    [Required]
    public string SubjectId { get; set; } = default!;

    public string RedirectUri { get; set; } = default!;

    /// <summary>
    /// Space-delimited granted scopes.
    /// </summary>
    public string Scopes { get; set; } = default!;

    /// <summary>
    /// PKCE code challenge (S256 hash).
    /// </summary>
    [Encrypted]
    public string? CodeChallenge { get; set; }

    public string? CodeChallengeMethod { get; set; }

    /// <summary>
    /// Nonce for OIDC.
    /// </summary>
    public string? Nonce { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public DateTime ExpiresAt { get; set; }

    public bool IsUsed { get; set; }
}

/// <summary>
/// Persisted grant (refresh tokens, reference tokens, device codes).
/// </summary>
public class PersistedGrant
{
    [Key]
    public string Id { get; set; } = default!;

    [Required]
    public string Type { get; set; } = default!; // refresh_token, reference_token, device_code

    [Required]
    public string ClientId { get; set; } = default!;

    [Required]
    public string SubjectId { get; set; } = default!;

    /// <summary>
    /// The grant value (hashed for refresh tokens).
    /// </summary>
    [Encrypted]
    public string Data { get; set; } = default!;

    /// <summary>
    /// Space-delimited granted scopes.
    /// </summary>
    public string Scopes { get; set; } = default!;

    /// <summary>
    /// Token family ID for refresh token rotation tracking.
    /// </summary>
    public string? FamilyId { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public DateTime ExpiresAt { get; set; }

    public DateTime? RevokedAt { get; set; }

    /// <summary>
    /// Reason for revocation.
    /// </summary>
    public string? RevocationReason { get; set; }

    public bool IsRevoked => RevokedAt.HasValue;
}

/// <summary>
/// User consent record for an OAuth2 client.
/// </summary>
public class UserConsent
{
    [Key]
    public string Id { get; set; } = Guid.NewGuid().ToString("N");

    [Required]
    public string SubjectId { get; set; } = default!;

    [Required]
    public string ClientId { get; set; } = default!;

    /// <summary>
    /// Space-delimited consented scopes.
    /// </summary>
    public string Scopes { get; set; } = default!;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public DateTime? ExpiresAt { get; set; }
}

/// <summary>
/// WebAuthn/PassKey credential registration.
/// </summary>
public class PassKeyCredential
{
    [Key]
    public string CredentialId { get; set; } = default!;

    [Required]
    public string UserId { get; set; } = default!;

    /// <summary>
    /// COSE public key (base64url encoded).
    /// </summary>
    [Encrypted]
    public string PublicKey { get; set; } = default!;

    /// <summary>
    /// Signature counter for replay protection.
    /// </summary>
    public uint SignCount { get; set; }

    /// <summary>
    /// Authenticator Attestation GUID.
    /// </summary>
    public string? AaGuid { get; set; }

    /// <summary>
    /// User-friendly name (e.g., "My YubiKey", "iPhone Face ID").
    /// </summary>
    public string? DisplayName { get; set; }

    /// <summary>
    /// Credential transport: usb, nfc, ble, internal.
    /// </summary>
    public string? Transports { get; set; }

    public bool IsActive { get; set; } = true;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public DateTime? LastUsedAt { get; set; }
}

/// <summary>
/// TOTP 2FA device registration.
/// </summary>
public class TotpDevice
{
    [Key]
    public string Id { get; set; } = Guid.NewGuid().ToString("N");

    [Required]
    public string UserId { get; set; } = default!;

    /// <summary>
    /// TOTP shared secret (base32 encoded, encrypted at rest).
    /// </summary>
    [Encrypted]
    public string SecretKey { get; set; } = default!;

    /// <summary>
    /// User-friendly label for the authenticator app.
    /// </summary>
    public string Label { get; set; } = "Cepha";

    /// <summary>
    /// Whether this device has been verified (user confirmed a code).
    /// </summary>
    public bool IsVerified { get; set; }

    public bool IsActive { get; set; } = true;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

/// <summary>
/// Backup recovery codes for 2FA.
/// </summary>
public class RecoveryCode
{
    [Key]
    public string Id { get; set; } = Guid.NewGuid().ToString("N");

    [Required]
    public string UserId { get; set; } = default!;

    [Encrypted]
    public string CodeHash { get; set; } = default!;

    public bool IsUsed { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public DateTime? UsedAt { get; set; }
}

/// <summary>
/// Security audit log entry (append-only, Merkle-chained).
/// </summary>
public class AuditEntry
{
    [Key]
    public long Id { get; set; }

    [Required]
    public string EventType { get; set; } = default!; // login, logout, token_issued, key_rotated, etc.

    public string? SubjectId { get; set; }

    public string? ClientId { get; set; }

    public string? IpAddress { get; set; }

    public string? UserAgent { get; set; }

    /// <summary>
    /// Event-specific details (JSON).
    /// </summary>
    public string? Details { get; set; }

    /// <summary>
    /// Success or failure.
    /// </summary>
    public bool Success { get; set; }

    /// <summary>
    /// SHA-256 hash of previous entry (Merkle chain integrity).
    /// </summary>
    public string? PreviousHash { get; set; }

    /// <summary>
    /// SHA-256 hash of this entry (computed from all fields + PreviousHash).
    /// </summary>
    public string EntryHash { get; set; } = default!;

    public DateTime Timestamp { get; set; } = DateTime.UtcNow;
}

/// <summary>
/// Service/app certificate issued by the identity server.
/// </summary>
public class IssuedCertificate
{
    [Key]
    public string CertificateId { get; set; } = Guid.NewGuid().ToString("N");

    [Required]
    public string SubjectName { get; set; } = default!; // e.g., "app:my-cepha-app" or "svc:gateway"

    [Required]
    public string IssuedTo { get; set; } = default!; // ClientId or UserId

    /// <summary>
    /// Certificate type: app, service, microservice, network_node.
    /// </summary>
    [Required]
    public string CertificateType { get; set; } = "app";

    /// <summary>
    /// Public key (PEM or JWK format).
    /// </summary>
    [Encrypted]
    public string PublicKey { get; set; } = default!;

    /// <summary>
    /// Merkle proof path from this certificate's leaf to the tree root.
    /// </summary>
    [Encrypted]
    public string? MerkleProof { get; set; }

    /// <summary>
    /// Merkle tree root hash at time of issuance.
    /// </summary>
    public string? MerkleRootHash { get; set; }

    /// <summary>
    /// Allowed permissions/scopes for this certificate (space-delimited).
    /// </summary>
    public string? Permissions { get; set; }

    public DateTime IssuedAt { get; set; } = DateTime.UtcNow;

    public DateTime ExpiresAt { get; set; }

    public DateTime? RevokedAt { get; set; }

    public string? RevocationReason { get; set; }

    public bool IsRevoked => RevokedAt.HasValue;
}
