using Cepha.IdentityServer.Configuration;
using Cepha.IdentityServer.Models;
using Cepha.IdentityServer.Security;
using Cepha.IdentityServer.Stores;

namespace Cepha.IdentityServer.Services;

/// <summary>
/// OAuth2/OIDC authorization service — handles authorization code flow + PKCE,
/// client credentials, and refresh token grants.
/// </summary>
public interface IOAuthService
{
    Task<AuthorizeResult> AuthorizeAsync(AuthorizeRequest request, CancellationToken ct = default);
    Task<TokenResult> ExchangeCodeAsync(CodeExchangeRequest request, CancellationToken ct = default);
    Task<TokenResult> ClientCredentialsAsync(string clientId, string clientSecret, string scopes, CancellationToken ct = default);
    Task<TokenResult> RefreshTokenAsync(string clientId, string refreshToken, CancellationToken ct = default);
    Task RevokeTokenAsync(string token, string? tokenType, CancellationToken ct = default);
    Task<UserInfoResult> GetUserInfoAsync(string accessToken, CancellationToken ct = default);
    OidcDiscoveryDocument GetDiscoveryDocument();
}

public class AuthorizeRequest
{
    public required string ClientId { get; init; }
    public required string RedirectUri { get; init; }
    public required string ResponseType { get; init; }
    public required string Scope { get; init; }
    public string? State { get; init; }
    public string? Nonce { get; init; }
    public string? CodeChallenge { get; init; }
    public string? CodeChallengeMethod { get; init; }
    public string? SubjectId { get; init; } // Set after user authenticates
}

public class AuthorizeResult
{
    public bool Success { get; init; }
    public string? RedirectUri { get; init; }
    public string? Code { get; init; }
    public string? State { get; init; }
    public string? Error { get; init; }
    public string? ErrorDescription { get; init; }
    public bool RequiresConsent { get; init; }
    public OAuthClient? Client { get; init; }
    public string[]? RequestedScopes { get; init; }
}

public class CodeExchangeRequest
{
    public required string ClientId { get; init; }
    public string? ClientSecret { get; init; }
    public required string Code { get; init; }
    public required string RedirectUri { get; init; }
    public string? CodeVerifier { get; init; }
}

public class TokenResult
{
    public bool Success { get; init; }
    public string? AccessToken { get; init; }
    public string? RefreshToken { get; init; }
    public string? IdToken { get; init; }
    public int ExpiresIn { get; init; }
    public string? TokenType { get; init; }
    public string? Scope { get; init; }
    public string? Error { get; init; }
    public string? ErrorDescription { get; init; }
}

public class UserInfoResult
{
    public bool Success { get; init; }
    public string? Sub { get; init; }
    public string? Name { get; init; }
    public string? Email { get; init; }
    public bool? EmailVerified { get; init; }
    public string? Error { get; init; }
    public IDictionary<string, string>? Claims { get; init; }
}

public class OidcDiscoveryDocument
{
    [JsonPropertyName("issuer")]
    public string Issuer { get; init; } = default!;

    [JsonPropertyName("authorization_endpoint")]
    public string AuthorizationEndpoint { get; init; } = default!;

    [JsonPropertyName("token_endpoint")]
    public string TokenEndpoint { get; init; } = default!;

    [JsonPropertyName("userinfo_endpoint")]
    public string UserinfoEndpoint { get; init; } = default!;

    [JsonPropertyName("jwks_uri")]
    public string JwksUri { get; init; } = default!;

    [JsonPropertyName("revocation_endpoint")]
    public string RevocationEndpoint { get; init; } = default!;

    [JsonPropertyName("response_types_supported")]
    public string[] ResponseTypesSupported { get; init; } = ["code"];

    [JsonPropertyName("grant_types_supported")]
    public string[] GrantTypesSupported { get; init; } = ["authorization_code", "client_credentials", "refresh_token"];

    [JsonPropertyName("subject_types_supported")]
    public string[] SubjectTypesSupported { get; init; } = ["public"];

    [JsonPropertyName("id_token_signing_alg_values_supported")]
    public string[] IdTokenSigningAlgValuesSupported { get; init; } = ["RS256"];

    [JsonPropertyName("scopes_supported")]
    public string[] ScopesSupported { get; init; } = ["openid", "profile", "email", "offline_access"];

    [JsonPropertyName("code_challenge_methods_supported")]
    public string[] CodeChallengeMethodsSupported { get; init; } = ["S256"];

    [JsonPropertyName("token_endpoint_auth_methods_supported")]
    public string[] TokenEndpointAuthMethodsSupported { get; init; } = ["client_secret_post", "none"];
}

public class OAuthService : IOAuthService
{
    private readonly IdentityServerOptions _options;
    private readonly IClientStore _clientStore;
    private readonly IAuthorizationCodeStore _codeStore;
    private readonly IConsentStore _consentStore;
    private readonly ITokenService _tokenService;
    private readonly IAuditStore _auditStore;

    public OAuthService(
        IdentityServerOptions options,
        IClientStore clientStore,
        IAuthorizationCodeStore codeStore,
        IConsentStore consentStore,
        ITokenService tokenService,
        IAuditStore auditStore)
    {
        _options = options;
        _clientStore = clientStore;
        _codeStore = codeStore;
        _consentStore = consentStore;
        _tokenService = tokenService;
        _auditStore = auditStore;
    }

    public async Task<AuthorizeResult> AuthorizeAsync(AuthorizeRequest request, CancellationToken ct = default)
    {
        // 1. Validate client
        var client = await _clientStore.FindByIdAsync(request.ClientId, ct);
        if (client == null || !client.IsActive)
            return AuthorizeError("invalid_client", "Client not found or inactive");

        // 2. Validate redirect URI
        var allowedUris = client.RedirectUris.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (!allowedUris.Contains(request.RedirectUri))
            return AuthorizeError("invalid_request", "Redirect URI not registered");

        // 3. Validate response type
        if (request.ResponseType != "code")
            return AuthorizeError("unsupported_response_type", "Only 'code' is supported");

        // 4. Enforce PKCE for public clients
        if (client.RequirePkce && string.IsNullOrEmpty(request.CodeChallenge))
            return AuthorizeError("invalid_request", "PKCE code_challenge required");

        if (!string.IsNullOrEmpty(request.CodeChallenge) && request.CodeChallengeMethod != "S256")
            return AuthorizeError("invalid_request", "Only S256 code_challenge_method supported");

        // 5. Validate scopes
        var requestedScopes = request.Scope.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var allowedScopes = client.AllowedScopes.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var invalidScopes = requestedScopes.Except(allowedScopes).ToArray();
        if (invalidScopes.Length > 0)
            return AuthorizeError("invalid_scope", $"Scopes not allowed: {string.Join(", ", invalidScopes)}");

        // 6. Check user consent (if user is authenticated)
        if (request.SubjectId != null)
        {
            var consent = await _consentStore.FindAsync(request.SubjectId, request.ClientId, ct);
            var consentedScopes = consent?.Scopes.Split(' ', StringSplitOptions.RemoveEmptyEntries) ?? [];
            var unconsentedScopes = requestedScopes.Where(s => s != "openid").Except(consentedScopes).ToArray();

            if (unconsentedScopes.Length > 0)
            {
                return new AuthorizeResult
                {
                    Success = false,
                    RequiresConsent = true,
                    Client = client,
                    RequestedScopes = requestedScopes,
                    State = request.State
                };
            }

            // Generate authorization code
            var code = GenerateCode();
            var authCode = new AuthorizationCode
            {
                Code = code,
                ClientId = request.ClientId,
                SubjectId = request.SubjectId,
                RedirectUri = request.RedirectUri,
                Scopes = request.Scope,
                CodeChallenge = request.CodeChallenge,
                CodeChallengeMethod = request.CodeChallengeMethod,
                Nonce = request.Nonce,
                ExpiresAt = DateTime.UtcNow.AddSeconds(_options.AuthorizationCodeLifetimeSeconds),
            };

            await _codeStore.CreateAsync(authCode, ct);

            await _auditStore.AppendAsync(new AuditEntry
            {
                EventType = "authorization_code_issued",
                SubjectId = request.SubjectId,
                ClientId = request.ClientId,
                Success = true,
                Details = $"scopes={request.Scope}"
            }, ct);

            var separator = request.RedirectUri.Contains('?') ? "&" : "?";
            var redirectUri = $"{request.RedirectUri}{separator}code={Uri.EscapeDataString(code)}";
            if (!string.IsNullOrEmpty(request.State))
                redirectUri += $"&state={Uri.EscapeDataString(request.State)}";

            return new AuthorizeResult
            {
                Success = true,
                RedirectUri = redirectUri,
                Code = code,
                State = request.State
            };
        }

        // User not authenticated — return client info for login page
        return new AuthorizeResult
        {
            Success = false,
            Client = client,
            RequestedScopes = requestedScopes,
            State = request.State
        };
    }

    public async Task<TokenResult> ExchangeCodeAsync(CodeExchangeRequest request, CancellationToken ct = default)
    {
        // 1. Validate client
        var client = await _clientStore.FindByIdAsync(request.ClientId, ct);
        if (client == null || !client.IsActive)
            return TokenError("invalid_client", "Client not found or inactive");

        // 2. Validate client secret for confidential clients
        if (client.ClientType == ClientType.Confidential)
        {
            if (string.IsNullOrEmpty(request.ClientSecret) ||
                !await _clientStore.ValidateSecretAsync(request.ClientId, request.ClientSecret, ct))
                return TokenError("invalid_client", "Invalid client secret");
        }

        // 3. Consume authorization code (single-use)
        var authCode = await _codeStore.ConsumeAsync(request.Code, ct);
        if (authCode == null)
            return TokenError("invalid_grant", "Authorization code invalid, expired, or already used");

        // 4. Validate redirect URI matches
        if (authCode.RedirectUri != request.RedirectUri)
            return TokenError("invalid_grant", "Redirect URI mismatch");

        // 5. Verify PKCE
        if (!string.IsNullOrEmpty(authCode.CodeChallenge))
        {
            if (string.IsNullOrEmpty(request.CodeVerifier))
                return TokenError("invalid_grant", "PKCE code_verifier required");

            var computedChallenge = ComputeS256Challenge(request.CodeVerifier);
            if (computedChallenge != authCode.CodeChallenge)
                return TokenError("invalid_grant", "PKCE verification failed");
        }

        // 6. Issue tokens
        var accessTokenResult = await _tokenService.CreateAccessTokenAsync(new TokenRequest
        {
            SubjectId = authCode.SubjectId,
            ClientId = authCode.ClientId,
            Scopes = authCode.Scopes,
            Nonce = authCode.Nonce,
        }, ct);

        string? refreshToken = null;
        var scopes = authCode.Scopes.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (scopes.Contains("offline_access") && client.AllowedGrantTypes.Contains("refresh_token"))
        {
            var refreshResult = await _tokenService.CreateRefreshTokenAsync(
                authCode.SubjectId, authCode.ClientId, authCode.Scopes, ct);
            refreshToken = refreshResult.RefreshToken;
        }

        return new TokenResult
        {
            Success = true,
            AccessToken = accessTokenResult.Token,
            RefreshToken = refreshToken,
            ExpiresIn = client.AccessTokenLifetimeSeconds,
            TokenType = "Bearer",
            Scope = authCode.Scopes,
        };
    }

    public async Task<TokenResult> ClientCredentialsAsync(
        string clientId, string clientSecret, string scopes, CancellationToken ct = default)
    {
        var client = await _clientStore.FindByIdAsync(clientId, ct);
        if (client == null || !client.IsActive)
            return TokenError("invalid_client", "Client not found or inactive");

        if (client.ClientType != ClientType.Confidential && client.ClientType != ClientType.Service)
            return TokenError("unauthorized_client", "Client credentials grant requires confidential or service client");

        if (!client.AllowedGrantTypes.Contains("client_credentials"))
            return TokenError("unauthorized_client", "Grant type not allowed");

        if (!await _clientStore.ValidateSecretAsync(clientId, clientSecret, ct))
            return TokenError("invalid_client", "Invalid client secret");

        var accessTokenResult = await _tokenService.CreateAccessTokenAsync(new TokenRequest
        {
            SubjectId = $"client:{clientId}",
            ClientId = clientId,
            Scopes = scopes,
        }, ct);

        return new TokenResult
        {
            Success = true,
            AccessToken = accessTokenResult.Token,
            ExpiresIn = client.AccessTokenLifetimeSeconds,
            TokenType = "Bearer",
            Scope = scopes,
        };
    }

    public async Task<TokenResult> RefreshTokenAsync(
        string clientId, string refreshToken, CancellationToken ct = default)
    {
        try
        {
            var result = await _tokenService.RotateRefreshTokenAsync(refreshToken, ct);
            return new TokenResult
            {
                Success = true,
                AccessToken = result.Token,
                RefreshToken = result.RefreshToken,
                ExpiresIn = (int)(result.ExpiresAt - DateTime.UtcNow).TotalSeconds,
                TokenType = "Bearer",
                Scope = result.Scope,
            };
        }
        catch (Exception ex)
        {
            return TokenError("invalid_grant", ex.Message);
        }
    }

    public async Task RevokeTokenAsync(string token, string? tokenType, CancellationToken ct = default)
    {
        if (tokenType == "refresh_token" || tokenType == null)
        {
            await _tokenService.RevokeRefreshTokenAsync(token, "user_revocation", ct);
        }
    }

    public async Task<UserInfoResult> GetUserInfoAsync(string accessToken, CancellationToken ct = default)
    {
        var principal = _tokenService.ValidateAccessToken(accessToken);
        if (principal == null)
            return new UserInfoResult { Success = false, Error = "invalid_token" };

        var sub = principal.FindFirst("sub")?.Value;
        var scopes = principal.FindFirst("scope")?.Value?.Split(' ') ?? [];

        var claims = new Dictionary<string, string>();
        if (sub != null) claims["sub"] = sub;

        if (scopes.Contains("profile"))
        {
            var name = principal.FindFirst("name")?.Value;
            if (name != null) claims["name"] = name;
            var preferred = principal.FindFirst("preferred_username")?.Value;
            if (preferred != null) claims["preferred_username"] = preferred;
        }

        if (scopes.Contains("email"))
        {
            var email = principal.FindFirst("email")?.Value;
            if (email != null) claims["email"] = email;
        }

        return await Task.FromResult(new UserInfoResult
        {
            Success = true,
            Sub = sub,
            Claims = claims,
        });
    }

    public OidcDiscoveryDocument GetDiscoveryDocument()
    {
        return new OidcDiscoveryDocument
        {
            Issuer = _options.Issuer,
            AuthorizationEndpoint = $"{_options.Issuer}/authorize",
            TokenEndpoint = $"{_options.Issuer}/token",
            UserinfoEndpoint = $"{_options.Issuer}/userinfo",
            JwksUri = $"{_options.Issuer}/.well-known/jwks.json",
            RevocationEndpoint = $"{_options.Issuer}/revoke",
        };
    }

    private static string GenerateCode()
    {
        var bytes = new byte[32];
        RandomNumberGenerator.Fill(bytes);
        return Convert.ToBase64String(bytes).Replace("+", "-").Replace("/", "_").TrimEnd('=');
    }

    private static string ComputeS256Challenge(string codeVerifier)
    {
        var hash = SHA256.HashData(Encoding.ASCII.GetBytes(codeVerifier));
        return Convert.ToBase64String(hash).Replace("+", "-").Replace("/", "_").TrimEnd('=');
    }

    private static AuthorizeResult AuthorizeError(string error, string description)
        => new() { Success = false, Error = error, ErrorDescription = description };

    private static TokenResult TokenError(string error, string description)
        => new() { Success = false, Error = error, ErrorDescription = description };
}
