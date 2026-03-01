using Cepha.IdentityServer.Models;
using EntityCrypt.EFCore.Context;

namespace Cepha.IdentityServer.Stores;

/// <summary>
/// EF Core DbContext for Cepha.IdentityServer with EntityCrypt transparent encryption.
/// </summary>
public class IdentityServerDbContext : DbContext
{
    public DbSet<OAuthClient> Clients => Set<OAuthClient>();
    public DbSet<OAuthScope> Scopes => Set<OAuthScope>();
    public DbSet<AuthorizationCode> AuthorizationCodes => Set<AuthorizationCode>();
    public DbSet<PersistedGrant> PersistedGrants => Set<PersistedGrant>();
    public DbSet<UserConsent> UserConsents => Set<UserConsent>();
    public DbSet<PassKeyCredential> PassKeyCredentials => Set<PassKeyCredential>();
    public DbSet<TotpDevice> TotpDevices => Set<TotpDevice>();
    public DbSet<RecoveryCode> RecoveryCodes => Set<RecoveryCode>();
    public DbSet<AuditEntry> AuditEntries => Set<AuditEntry>();
    public DbSet<IssuedCertificate> IssuedCertificates => Set<IssuedCertificate>();

    public IdentityServerDbContext(DbContextOptions<IdentityServerDbContext> options)
        : base(options) { }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // === OAuthClient ===
        modelBuilder.Entity<OAuthClient>(e =>
        {
            e.HasIndex(c => c.ClientName);
            e.HasIndex(c => c.IsActive);
        });

        // === AuthorizationCode ===
        modelBuilder.Entity<AuthorizationCode>(e =>
        {
            e.HasIndex(c => c.ClientId);
            e.HasIndex(c => c.SubjectId);
            e.HasIndex(c => c.ExpiresAt);
        });

        // === PersistedGrant ===
        modelBuilder.Entity<PersistedGrant>(e =>
        {
            e.HasIndex(g => g.ClientId);
            e.HasIndex(g => g.SubjectId);
            e.HasIndex(g => g.Type);
            e.HasIndex(g => g.FamilyId);
            e.HasIndex(g => g.ExpiresAt);
        });

        // === UserConsent ===
        modelBuilder.Entity<UserConsent>(e =>
        {
            e.HasIndex(c => new { c.SubjectId, c.ClientId }).IsUnique();
        });

        // === PassKeyCredential ===
        modelBuilder.Entity<PassKeyCredential>(e =>
        {
            e.HasIndex(p => p.UserId);
        });

        // === TotpDevice ===
        modelBuilder.Entity<TotpDevice>(e =>
        {
            e.HasIndex(t => t.UserId);
        });

        // === RecoveryCode ===
        modelBuilder.Entity<RecoveryCode>(e =>
        {
            e.HasIndex(r => r.UserId);
        });

        // === AuditEntry ===
        modelBuilder.Entity<AuditEntry>(e =>
        {
            e.HasIndex(a => a.EventType);
            e.HasIndex(a => a.SubjectId);
            e.HasIndex(a => a.Timestamp);
            e.Property(a => a.Id).ValueGeneratedOnAdd();
        });

        // === IssuedCertificate ===
        modelBuilder.Entity<IssuedCertificate>(e =>
        {
            e.HasIndex(c => c.IssuedTo);
            e.HasIndex(c => c.CertificateType);
            e.HasIndex(c => c.ExpiresAt);
        });

        SeedStandardScopes(modelBuilder);
    }

    private static void SeedStandardScopes(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<OAuthScope>().HasData(
            new OAuthScope
            {
                Name = "openid",
                DisplayName = "OpenID",
                Description = "Your user identifier",
                ClaimTypes = "sub",
                RequireConsent = false,
                IsStandard = true
            },
            new OAuthScope
            {
                Name = "profile",
                DisplayName = "Profile",
                Description = "Your name and profile information",
                ClaimTypes = "name preferred_username",
                RequireConsent = true,
                IsStandard = true
            },
            new OAuthScope
            {
                Name = "email",
                DisplayName = "Email",
                Description = "Your email address",
                ClaimTypes = "email email_verified",
                RequireConsent = true,
                IsStandard = true
            },
            new OAuthScope
            {
                Name = "offline_access",
                DisplayName = "Offline Access",
                Description = "Access your data when you are not online",
                ClaimTypes = "",
                RequireConsent = true,
                IsStandard = true
            }
        );
    }
}
