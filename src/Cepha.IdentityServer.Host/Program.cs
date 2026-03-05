using Cepha.IdentityServer;
using Cepha.IdentityServer.Middleware;

var builder = WebApplication.CreateBuilder(args);

// Cepha Identity Server
builder.Services.AddCephaIdentityServer(opts =>
{
    opts.Issuer = "https://localhost:5001";
    opts.ConnectionString = "Data Source=cepha_identity.db";
    opts.UseMerkleKeyManagement = true;
    opts.UsePostQuantumCrypto = true;
    opts.RsaKeySize = 4096;
    opts.Pbkdf2Iterations = 600_000;
    opts.DefaultAccessTokenLifetimeSeconds = 3600;
    opts.DefaultRefreshTokenLifetimeSeconds = 2_592_000;
    opts.LoginRateLimitPerMinute = 10;
    opts.RateLimitPerMinute = 60;
});

builder.Services.AddControllers();
builder.Services.AddCors(o => o.AddDefaultPolicy(p =>
    p.AllowAnyOrigin().AllowAnyMethod().AllowAnyHeader()));

var app = builder.Build();

// Initialize DB + signing keys
await app.Services.InitializeCephaIdentityServerAsync();

// Security middleware pipeline (order matters)
app.UseCephaSecurityHeaders();
app.UseCephaRateLimiter();
app.UseCors();
app.UseRouting();
app.MapControllers();

app.MapGet("/", () => Results.Ok(new
{
    name = "Cepha Identity Server",
    version = "2.1.0",
    security = new
    {
        rsa = "RSA-4096",
        pbkdf2 = "HMACSHA512 (600K iterations)",
        pqc = "ML-KEM-768 (FIPS 203)",
        merkle = "Vᵝε Consensus + auto-revocation on tampering",
        auditChain = "SHA-256 Merkle-linked",
        threatDetection = "Real-time (brute force, credential stuffing, token abuse) — wired to all auth endpoints",
        incidentResponse = "Auto-remediation + webhook notifications",
        securityHeaders = "OWASP Secure Headers Project",
        rateLimiting = "Adaptive IP-based (strict/general)"
    },
    endpoints = new
    {
        discovery = "/.well-known/openid-configuration",
        jwks = "/.well-known/jwks.json",
        authorize = "/authorize",
        token = "/token",
        userinfo = "/userinfo",
        admin_clients = "/admin/clients",
        admin_certificates = "/admin/certificates",
        admin_audit = "/admin/audit",
        admin_security_report = "/admin/security-report",
        admin_security_scan = "/admin/security-scan",
        admin_threats = "/admin/threats",
        admin_incidents = "/admin/incidents",
        admin_webhooks = "/admin/webhooks",
        admin_pqc_keygen = "/admin/pqc/keygen"
    }
}));

app.Run();
