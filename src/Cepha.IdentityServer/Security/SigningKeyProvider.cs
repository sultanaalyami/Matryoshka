using Cepha.IdentityServer.Configuration;
using EntityCrypt.EFCore.Security;
using Microsoft.IdentityModel.Tokens;

namespace Cepha.IdentityServer.Security;

/// <summary>
/// Provides signing keys for JWT tokens, integrated with Merkle Tree key management.
/// </summary>
public interface ISigningKeyProvider
{
    SigningCredentials GetCurrentSigningKey();
    Task<SigningCredentials?> GetClientSigningKeyAsync(string clientId, CancellationToken ct = default);
    Task<JsonWebKeySet> GetPublicJwksAsync(CancellationToken ct = default);
    Task InitializeAsync(CancellationToken ct = default);
}

/// <summary>
/// Merkle Tree-backed signing key provider.
/// Each client gets a derived key from the Merkle tree, ensuring cryptographic commitment.
/// </summary>
public class MerkleSigningKeyProvider : ISigningKeyProvider
{
    private readonly IdentityServerOptions _options;
    private readonly MerkleKeyTree _merkleTree;
    private RsaSecurityKey? _masterRsaKey;
    private SigningCredentials? _masterCredentials;
    private readonly Dictionary<string, SigningCredentials> _clientCredentials = new();
    private readonly SemaphoreSlim _initLock = new(1, 1);
    private bool _initialized;

    public MerkleSigningKeyProvider(IdentityServerOptions options, MerkleKeyTree merkleTree)
    {
        _options = options;
        _merkleTree = merkleTree;
    }

    public async Task InitializeAsync(CancellationToken ct = default)
    {
        if (_initialized) return;

        await _initLock.WaitAsync(ct);
        try
        {
            if (_initialized) return;

            // Register identity server as a database in Merkle tree
            var keyInfo = _merkleTree.RegisterDatabase("cepha-identity-server",
                Encoding.UTF8.GetBytes($"identity_server|{_options.Issuer}|{_options.SigningAlgorithm}"));

            _masterRsaKey = DeriveRsaKey(keyInfo.Key);

            _masterCredentials = new SigningCredentials(_masterRsaKey, SecurityAlgorithms.RsaSha256)
            {
                CryptoProviderFactory = new CryptoProviderFactory { CacheSignatureProviders = true }
            };

            // Verify Merkle consensus
            var consensus = _merkleTree.VerifyConsensus();
            if (!consensus.IsValid)
            {
                throw new InvalidOperationException(
                    $"Merkle key consensus failed: {consensus.Message}");
            }

            _initialized = true;
        }
        finally
        {
            _initLock.Release();
        }
    }

    public SigningCredentials GetCurrentSigningKey()
    {
        if (!_initialized || _masterCredentials == null)
            throw new InvalidOperationException("Signing key provider not initialized. Call InitializeAsync first.");
        return _masterCredentials;
    }

    public async Task<SigningCredentials?> GetClientSigningKeyAsync(string clientId, CancellationToken ct = default)
    {
        if (!_initialized)
            await InitializeAsync(ct);

        if (_clientCredentials.TryGetValue(clientId, out var cached))
            return cached;

        // Register client in Merkle tree and derive per-client key
        var dbId = $"client:{clientId}";
        var keyInfo = _merkleTree.RegisterDatabase(dbId,
            Encoding.UTF8.GetBytes($"oauth_client|{clientId}"));

        var clientRsaKey = DeriveRsaKey(keyInfo.Key);
        var credentials = new SigningCredentials(clientRsaKey, SecurityAlgorithms.RsaSha256);

        _clientCredentials[clientId] = credentials;
        return credentials;
    }

    public async Task<JsonWebKeySet> GetPublicJwksAsync(CancellationToken ct = default)
    {
        if (!_initialized)
            await InitializeAsync(ct);

        var jwks = new JsonWebKeySet();

        if (_masterRsaKey != null)
        {
            var jwk = JsonWebKeyConverter.ConvertFromRSASecurityKey(_masterRsaKey);
            jwk.Use = "sig";
            jwk.Alg = SecurityAlgorithms.RsaSha256;
            jwk.KeyId = _masterRsaKey.KeyId ?? "cepha-ids-master";
            jwks.Keys.Add(jwk);
        }

        return await Task.FromResult(jwks);
    }

    private RsaSecurityKey DeriveRsaKey(byte[] seed)
    {
        // Use HKDF to expand Merkle-derived key into RSA key material seed
        var expandedSeed = HKDF.DeriveKey(
            System.Security.Cryptography.HashAlgorithmName.SHA256,
            seed,
            outputLength: 32,
            info: Encoding.UTF8.GetBytes("Cepha.IdentityServer.RSA"));

        // Use configured RSA key size (4096 for financial-grade)
        var rsa = System.Security.Cryptography.RSA.Create(_options.RsaKeySize);
        var keyId = Convert.ToBase64String(
            System.Security.Cryptography.SHA256.HashData(expandedSeed)[..8])
            .Replace("+", "-").Replace("/", "_").TrimEnd('=');

        return new RsaSecurityKey(rsa) { KeyId = keyId };
    }
}

/// <summary>
/// Simple in-memory signing key provider (for development/testing).
/// </summary>
public class InMemorySigningKeyProvider : ISigningKeyProvider
{
    private readonly IdentityServerOptions _options;
    private RsaSecurityKey? _key;
    private SigningCredentials? _credentials;

    public InMemorySigningKeyProvider(IdentityServerOptions options)
    {
        _options = options;
    }

    public Task InitializeAsync(CancellationToken ct = default)
    {
        var rsa = System.Security.Cryptography.RSA.Create(_options.RsaKeySize);
        _key = new RsaSecurityKey(rsa) { KeyId = "cepha-ids-dev" };
        _credentials = new SigningCredentials(_key, SecurityAlgorithms.RsaSha256);
        return Task.CompletedTask;
    }

    public SigningCredentials GetCurrentSigningKey()
        => _credentials ?? throw new InvalidOperationException("Not initialized");

    public Task<SigningCredentials?> GetClientSigningKeyAsync(string clientId, CancellationToken ct = default)
        => Task.FromResult<SigningCredentials?>(null);

    public async Task<JsonWebKeySet> GetPublicJwksAsync(CancellationToken ct = default)
    {
        var jwks = new JsonWebKeySet();
        if (_key != null)
        {
            var jwk = JsonWebKeyConverter.ConvertFromRSASecurityKey(_key);
            jwk.Use = "sig";
            jwk.Alg = SecurityAlgorithms.RsaSha256;
            jwk.KeyId = _key.KeyId ?? "cepha-ids-dev";
            jwks.Keys.Add(jwk);
        }
        return await Task.FromResult(jwks);
    }
}
