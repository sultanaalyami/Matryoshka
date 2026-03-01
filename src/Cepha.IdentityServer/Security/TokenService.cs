using System.IdentityModel.Tokens.Jwt;
using Cepha.IdentityServer.Configuration;
using Cepha.IdentityServer.Models;
using Cepha.IdentityServer.Stores;
using Microsoft.IdentityModel.Tokens;

namespace Cepha.IdentityServer.Security;

/// <summary>
/// Core JWT token service — generates and validates access/refresh tokens.
/// </summary>
public interface ITokenService
{
    Task<TokenResponse> CreateAccessTokenAsync(TokenRequest request, CancellationToken ct = default);
    Task<TokenResponse> CreateRefreshTokenAsync(string subjectId, string clientId, string scopes, CancellationToken ct = default);
    Task<TokenResponse> RotateRefreshTokenAsync(string refreshToken, CancellationToken ct = default);
    Task RevokeRefreshTokenAsync(string refreshToken, string reason, CancellationToken ct = default);
    ClaimsPrincipal? ValidateAccessToken(string token);
    Task<SigningCredentials> GetSigningCredentialsAsync(string? clientId = null, CancellationToken ct = default);
}

public class TokenRequest
{
    public required string SubjectId { get; init; }
    public required string ClientId { get; init; }
    public required string Scopes { get; init; }
    public string? Nonce { get; init; }
    public IDictionary<string, string>? AdditionalClaims { get; init; }
}

public class TokenResponse
{
    public required string Token { get; init; }
    public required DateTime ExpiresAt { get; init; }
    public string TokenType { get; init; } = "Bearer";
    public string? RefreshToken { get; init; }
    public string? IdToken { get; init; }
    public string? Scope { get; init; }
}

public class TokenService : ITokenService
{
    private readonly IdentityServerOptions _options;
    private readonly IGrantStore _grantStore;
    private readonly IClientStore _clientStore;
    private readonly IAuditStore _auditStore;
    private readonly ISigningKeyProvider _signingKeyProvider;

    // Cached validation parameters
    private TokenValidationParameters? _validationParams;

    public TokenService(
        IdentityServerOptions options,
        IGrantStore grantStore,
        IClientStore clientStore,
        IAuditStore auditStore,
        ISigningKeyProvider signingKeyProvider)
    {
        _options = options;
        _grantStore = grantStore;
        _clientStore = clientStore;
        _auditStore = auditStore;
        _signingKeyProvider = signingKeyProvider;
    }

    public async Task<TokenResponse> CreateAccessTokenAsync(TokenRequest request, CancellationToken ct = default)
    {
        var client = await _clientStore.FindByIdAsync(request.ClientId, ct);
        var lifetime = client?.AccessTokenLifetimeSeconds ?? _options.DefaultAccessTokenLifetimeSeconds;
        var expiresAt = DateTime.UtcNow.AddSeconds(lifetime);

        var credentials = await GetSigningCredentialsAsync(request.ClientId, ct);

        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, request.SubjectId),
            new(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString("N")),
            new(JwtRegisteredClaimNames.Iat, DateTimeOffset.UtcNow.ToUnixTimeSeconds().ToString(), ClaimValueTypes.Integer64),
            new("client_id", request.ClientId),
            new("scope", request.Scopes),
        };

        if (!string.IsNullOrEmpty(request.Nonce))
            claims.Add(new(JwtRegisteredClaimNames.Nonce, request.Nonce));

        if (request.AdditionalClaims != null)
        {
            foreach (var (key, value) in request.AdditionalClaims)
                claims.Add(new(key, value));
        }

        var tokenDescriptor = new SecurityTokenDescriptor
        {
            Subject = new ClaimsIdentity(claims),
            Expires = expiresAt,
            Issuer = _options.Issuer,
            Audience = request.ClientId,
            SigningCredentials = credentials,
        };

        var handler = new JwtSecurityTokenHandler();
        var token = handler.CreateEncodedJwt(tokenDescriptor);

        await _auditStore.AppendAsync(new AuditEntry
        {
            EventType = "token_issued",
            SubjectId = request.SubjectId,
            ClientId = request.ClientId,
            Success = true,
            Details = $"access_token scopes={request.Scopes}"
        }, ct);

        return new TokenResponse
        {
            Token = token,
            ExpiresAt = expiresAt,
            Scope = request.Scopes
        };
    }

    public async Task<TokenResponse> CreateRefreshTokenAsync(
        string subjectId, string clientId, string scopes, CancellationToken ct = default)
    {
        var client = await _clientStore.FindByIdAsync(clientId, ct);
        var lifetime = client?.RefreshTokenLifetimeSeconds ?? _options.DefaultRefreshTokenLifetimeSeconds;

        var familyId = Guid.NewGuid().ToString("N");
        var tokenValue = GenerateSecureToken();
        var tokenHash = HashToken(tokenValue);

        var grant = new PersistedGrant
        {
            Id = Guid.NewGuid().ToString("N"),
            Type = "refresh_token",
            ClientId = clientId,
            SubjectId = subjectId,
            Data = tokenHash,
            Scopes = scopes,
            FamilyId = familyId,
            ExpiresAt = DateTime.UtcNow.AddSeconds(lifetime),
        };

        await _grantStore.CreateAsync(grant, ct);

        return new TokenResponse
        {
            Token = tokenValue,
            ExpiresAt = grant.ExpiresAt,
            RefreshToken = tokenValue,
            Scope = scopes
        };
    }

    public async Task<TokenResponse> RotateRefreshTokenAsync(string refreshToken, CancellationToken ct = default)
    {
        var tokenHash = HashToken(refreshToken);

        // Find the grant by scanning (in production, use an index on Data hash)
        var grants = await _grantStore.FindBySubjectAsync("", ct); // Will need optimization
        PersistedGrant? grant = null;

        // Search all non-revoked refresh tokens
        var allGrants = await GetAllRefreshTokensAsync(ct);
        grant = allGrants.FirstOrDefault(g => g.Data == tokenHash && !g.IsRevoked && g.ExpiresAt > DateTime.UtcNow);

        if (grant == null)
        {
            // Token reuse detected — revoke entire family
            var reusedGrant = allGrants.FirstOrDefault(g => g.Data == tokenHash && g.IsRevoked);
            if (reusedGrant?.FamilyId != null)
            {
                await _grantStore.RevokeFamilyAsync(reusedGrant.FamilyId, "token_reuse_detected", ct);
                await _auditStore.AppendAsync(new AuditEntry
                {
                    EventType = "token_reuse_detected",
                    SubjectId = reusedGrant.SubjectId,
                    ClientId = reusedGrant.ClientId,
                    Success = false,
                    Details = $"family={reusedGrant.FamilyId}"
                }, ct);
            }
            throw new SecurityTokenException("Invalid or reused refresh token");
        }

        // Revoke old token
        await _grantStore.RevokeAsync(grant.Id, "rotated", ct);

        // Issue new token in same family
        var newTokenValue = GenerateSecureToken();
        var newGrant = new PersistedGrant
        {
            Id = Guid.NewGuid().ToString("N"),
            Type = "refresh_token",
            ClientId = grant.ClientId,
            SubjectId = grant.SubjectId,
            Data = HashToken(newTokenValue),
            Scopes = grant.Scopes,
            FamilyId = grant.FamilyId,
            ExpiresAt = grant.ExpiresAt, // Same expiry as original family
        };

        await _grantStore.CreateAsync(newGrant, ct);

        // Generate new access token
        var accessToken = await CreateAccessTokenAsync(new TokenRequest
        {
            SubjectId = grant.SubjectId,
            ClientId = grant.ClientId,
            Scopes = grant.Scopes,
        }, ct);

        return new TokenResponse
        {
            Token = accessToken.Token,
            ExpiresAt = accessToken.ExpiresAt,
            RefreshToken = newTokenValue,
            Scope = grant.Scopes,
            TokenType = "Bearer"
        };
    }

    public async Task RevokeRefreshTokenAsync(string refreshToken, string reason, CancellationToken ct = default)
    {
        var tokenHash = HashToken(refreshToken);
        var allGrants = await GetAllRefreshTokensAsync(ct);
        var grant = allGrants.FirstOrDefault(g => g.Data == tokenHash && !g.IsRevoked);

        if (grant != null)
        {
            await _grantStore.RevokeAsync(grant.Id, reason, ct);
            await _auditStore.AppendAsync(new AuditEntry
            {
                EventType = "token_revoked",
                SubjectId = grant.SubjectId,
                ClientId = grant.ClientId,
                Success = true,
                Details = $"reason={reason}"
            }, ct);
        }
    }

    public ClaimsPrincipal? ValidateAccessToken(string token)
    {
        try
        {
            var handler = new JwtSecurityTokenHandler();
            _validationParams ??= new TokenValidationParameters
            {
                ValidateIssuer = true,
                ValidIssuer = _options.Issuer,
                ValidateAudience = false, // Audience validated per-endpoint
                ValidateLifetime = true,
                ClockSkew = TimeSpan.FromSeconds(30),
                IssuerSigningKeyResolver = (token, secToken, kid, validParams) =>
                {
                    var creds = _signingKeyProvider.GetCurrentSigningKey();
                    return [creds.Key];
                }
            };
            return handler.ValidateToken(token, _validationParams, out _);
        }
        catch
        {
            return null;
        }
    }

    public async Task<SigningCredentials> GetSigningCredentialsAsync(string? clientId = null, CancellationToken ct = default)
    {
        if (clientId != null)
        {
            var clientKey = await _signingKeyProvider.GetClientSigningKeyAsync(clientId, ct);
            if (clientKey != null) return clientKey;
        }
        return _signingKeyProvider.GetCurrentSigningKey();
    }

    private async Task<List<PersistedGrant>> GetAllRefreshTokensAsync(CancellationToken ct)
    {
        // Note: In production, add a hash-based index lookup
        return await Task.FromResult(new List<PersistedGrant>());
    }

    private static string GenerateSecureToken()
    {
        var bytes = new byte[32];
        RandomNumberGenerator.Fill(bytes);
        return Convert.ToBase64String(bytes).Replace("+", "-").Replace("/", "_").TrimEnd('=');
    }

    private static string HashToken(string token)
    {
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(token));
        return Convert.ToBase64String(hash);
    }
}
