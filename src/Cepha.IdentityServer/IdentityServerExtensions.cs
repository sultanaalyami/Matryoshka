using Cepha.IdentityServer.Configuration;
using Cepha.IdentityServer.Security;
using Cepha.IdentityServer.Services;
using Cepha.IdentityServer.Stores;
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
        if (options.UseMerkleKeyManagement)
            services.AddSingleton<ISigningKeyProvider>(new MerkleSigningKeyProvider(options));
        else
            services.AddSingleton<ISigningKeyProvider, InMemorySigningKeyProvider>();

        services.AddScoped<ITokenService, TokenService>();
        services.AddScoped<ICertificateAuthority, CertificateAuthority>();

        // Services
        services.AddScoped<IOAuthService, OAuthService>();
        services.AddSingleton<IPassKeyService, PassKeyService>();
        services.AddSingleton<ITotpService, TotpService>();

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
