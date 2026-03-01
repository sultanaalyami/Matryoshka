namespace Cepha.IdentityServer.Configuration;

/// <summary>
/// Identity server configuration options.
/// </summary>
public class IdentityServerOptions
{
    /// <summary>
    /// Issuer URI (e.g., "https://id.cepha.app").
    /// </summary>
    public string Issuer { get; set; } = "https://id.cepha.local";

    /// <summary>
    /// Signing algorithm: RS256, ES256, or EdDSA.
    /// </summary>
    public string SigningAlgorithm { get; set; } = "RS256";

    /// <summary>
    /// Authorization code lifetime in seconds (default 5 min).
    /// </summary>
    public int AuthorizationCodeLifetimeSeconds { get; set; } = 300;

    /// <summary>
    /// Default access token lifetime in seconds (default 1 hour).
    /// </summary>
    public int DefaultAccessTokenLifetimeSeconds { get; set; } = 3600;

    /// <summary>
    /// Default refresh token lifetime in seconds (default 30 days).
    /// </summary>
    public int DefaultRefreshTokenLifetimeSeconds { get; set; } = 2_592_000;

    /// <summary>
    /// Enable Merkle Tree key management (requires EntityCrypt).
    /// </summary>
    public bool UseMerkleKeyManagement { get; set; } = true;

    /// <summary>
    /// Maximum failed login attempts before lockout.
    /// </summary>
    public int MaxFailedAttempts { get; set; } = 5;

    /// <summary>
    /// Lockout duration in minutes.
    /// </summary>
    public int LockoutDurationMinutes { get; set; } = 15;

    /// <summary>
    /// Number of recovery codes to generate for 2FA.
    /// </summary>
    public int RecoveryCodeCount { get; set; } = 10;

    /// <summary>
    /// TOTP time step in seconds (standard: 30).
    /// </summary>
    public int TotpTimeStepSeconds { get; set; } = 30;

    /// <summary>
    /// TOTP tolerance window (accept codes +/- this many steps).
    /// </summary>
    public int TotpToleranceSteps { get; set; } = 1;

    /// <summary>
    /// Rate limit: max requests per minute per IP.
    /// </summary>
    public int RateLimitPerMinute { get; set; } = 60;

    /// <summary>
    /// Rate limit: max failed login attempts per minute per IP.
    /// </summary>
    public int LoginRateLimitPerMinute { get; set; } = 10;

    /// <summary>
    /// Database connection string for identity server persistence.
    /// </summary>
    public string ConnectionString { get; set; } = "Data Source=cepha_identity.db";
}
