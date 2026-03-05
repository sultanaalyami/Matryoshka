using Cepha.IdentityServer.Configuration;
using Cepha.IdentityServer.Security;
using Cepha.IdentityServer.Services;
using Cepha.IdentityServer.Stores;
using EntityCrypt.EFCore.Security;
using Microsoft.Extensions.DependencyInjection;

namespace Cepha.IdentityServer;

/// <summary>
/// DI registration for Cepha.IdentityServer services.
/// </summary>
public static class IdentityServerExtensions
{
    /// <summary>
    /// Registers all Cepha.IdentityServer services with the DI container.
    /// </summary>
    public static IServiceCollection AddCephaIdentityServer(
        this IServiceCollection services,
        Action<IdentityServerOptions>? configure = null)
    {
        var options = new IdentityServerOptions();
        configure?.Invoke(options);

        services.AddSingleton(options);

        // DbContext
        services.AddDbContext<IdentityServerDbContext>(opts =>
            opts.UseSqlite(options.ConnectionString));

        // Stores
        services.AddScoped<IClientStore, EfClientStore>();
        services.AddScoped<IGrantStore, EfGrantStore>();
        services.AddScoped<IAuthorizationCodeStore, EfAuthorizationCodeStore>();
        services.AddScoped<IConsentStore, EfConsentStore>();
        services.AddScoped<IPassKeyStore, EfPassKeyStore>();
        services.AddScoped<ITotpStore, EfTotpStore>();
        services.AddScoped<IAuditStore, EfAuditStore>();
        services.AddScoped<ICertificateStore, EfCertificateStore>();

        // Security
        services.AddSingleton<MerkleKeyTree>();

        if (options.UseMerkleKeyManagement)
            services.AddSingleton<ISigningKeyProvider>(sp =>
                new MerkleSigningKeyProvider(options, sp.GetRequiredService<MerkleKeyTree>()));
        else
            services.AddSingleton<ISigningKeyProvider>(sp =>
                new InMemorySigningKeyProvider(options));

        services.AddScoped<ITokenService, TokenService>();
        services.AddScoped<ICertificateAuthority, CertificateAuthority>();

        // Services
        services.AddScoped<IOAuthService, OAuthService>();
        services.AddScoped<IPassKeyService, PassKeyService>();
        services.AddScoped<ITotpService, TotpService>();

        // Post-quantum key exchange
        services.AddSingleton<IPostQuantumKeyExchange>(new PostQuantumKeyExchange(options));

        // Incident notification
        services.AddSingleton<IIncidentNotifier, IncidentNotifier>();

        // Threat detection & security scanning
        services.AddSingleton<IThreatDetectionService, ThreatDetectionService>();
        services.AddScoped<ISecurityScanner, SecurityScanner>();

        return services;
    }

    /// <summary>
    /// Initializes the identity server database and signing keys.
    /// </summary>
    public static async Task InitializeCephaIdentityServerAsync(this IServiceProvider services)
    {
        using var scope = services.CreateScope();

        // Ensure database exists
        var db = scope.ServiceProvider.GetRequiredService<IdentityServerDbContext>();
        await db.Database.EnsureCreatedAsync();

        // Initialize signing keys
        var signingKeyProvider = scope.ServiceProvider.GetRequiredService<ISigningKeyProvider>();
        await signingKeyProvider.InitializeAsync();
    }
}
