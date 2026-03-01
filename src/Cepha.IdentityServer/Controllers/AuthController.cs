using Cepha.IdentityServer.Security;
using Cepha.IdentityServer.Services;
using WasmMvcRuntime.Abstractions;

namespace Cepha.IdentityServer.Controllers;

/// <summary>
/// OAuth2/OIDC endpoints — authorization, token, discovery, userinfo, revocation.
/// </summary>
public class AuthController : Controller
{
    private readonly IOAuthService _oauthService;
    private readonly IPassKeyService _passKeyService;
    private readonly ITotpService _totpService;
    private readonly ISigningKeyProvider _signingKeyProvider;

    public AuthController(
        IOAuthService oauthService,
        IPassKeyService passKeyService,
        ITotpService totpService,
        ISigningKeyProvider signingKeyProvider)
    {
        _oauthService = oauthService;
        _passKeyService = passKeyService;
        _totpService = totpService;
        _signingKeyProvider = signingKeyProvider;
    }

    // ─── OIDC Discovery ─────────────────────────────────────────────

    [HttpGet("/.well-known/openid-configuration")]
    public IActionResult Discovery()
    {
        var doc = _oauthService.GetDiscoveryDocument();
        return Json(doc);
    }

    [HttpGet("/.well-known/jwks.json")]
    public async Task<IActionResult> Jwks()
    {
        var jwks = await _signingKeyProvider.GetPublicJwksAsync();
        return Json(jwks);
    }

    // ─── Authorization Endpoint ─────────────────────────────────────

    [HttpGet("/authorize")]
    public async Task<IActionResult> Authorize(
        string client_id,
        string redirect_uri,
        string response_type,
        string scope,
        string? state = null,
        string? nonce = null,
        string? code_challenge = null,
        string? code_challenge_method = null)
    {
        var result = await _oauthService.AuthorizeAsync(new AuthorizeRequest
        {
            ClientId = client_id,
            RedirectUri = redirect_uri,
            ResponseType = response_type,
            Scope = scope,
            State = state,
            Nonce = nonce,
            CodeChallenge = code_challenge,
            CodeChallengeMethod = code_challenge_method,
            SubjectId = GetCurrentUserId(),
        });

        if (result.Success && result.RedirectUri != null)
            return Redirect(result.RedirectUri);

        if (result.RequiresConsent)
            return View("Consent", result);

        if (result.Error != null)
            return Json(new { error = result.Error, error_description = result.ErrorDescription });

        // User not authenticated — show login
        return View("Login", new LoginViewModel
        {
            ClientId = client_id,
            RedirectUri = redirect_uri,
            ResponseType = response_type,
            Scope = scope,
            State = state,
            Nonce = nonce,
            CodeChallenge = code_challenge,
            CodeChallengeMethod = code_challenge_method,
        });
    }

    // ─── Token Endpoint ─────────────────────────────────────────────

    [HttpPost("/token")]
    [IgnoreAntiforgeryToken]
    public async Task<IActionResult> Token(
        string grant_type,
        string? client_id = null,
        string? client_secret = null,
        string? code = null,
        string? redirect_uri = null,
        string? code_verifier = null,
        string? refresh_token = null,
        string? scope = null)
    {
        TokenResult result;

        switch (grant_type)
        {
            case "authorization_code":
                if (client_id == null || code == null || redirect_uri == null)
                    return Json(new { error = "invalid_request", error_description = "Missing required parameters" });

                result = await _oauthService.ExchangeCodeAsync(new CodeExchangeRequest
                {
                    ClientId = client_id,
                    ClientSecret = client_secret,
                    Code = code,
                    RedirectUri = redirect_uri,
                    CodeVerifier = code_verifier,
                });
                break;

            case "client_credentials":
                if (client_id == null || client_secret == null || scope == null)
                    return Json(new { error = "invalid_request", error_description = "Missing required parameters" });

                result = await _oauthService.ClientCredentialsAsync(client_id, client_secret, scope);
                break;

            case "refresh_token":
                if (client_id == null || refresh_token == null)
                    return Json(new { error = "invalid_request", error_description = "Missing required parameters" });

                result = await _oauthService.RefreshTokenAsync(client_id, refresh_token);
                break;

            default:
                return Json(new { error = "unsupported_grant_type" });
        }

        if (!result.Success)
            return Json(new { error = result.Error, error_description = result.ErrorDescription });

        return Json(new
        {
            access_token = result.AccessToken,
            token_type = result.TokenType,
            expires_in = result.ExpiresIn,
            refresh_token = result.RefreshToken,
            scope = result.Scope,
            id_token = result.IdToken,
        });
    }

    // ─── UserInfo Endpoint ──────────────────────────────────────────

    [HttpGet("/userinfo")]
    public async Task<IActionResult> UserInfo()
    {
        var authHeader = GetAuthorizationHeader();
        if (string.IsNullOrEmpty(authHeader) || !authHeader.StartsWith("Bearer "))
            return Json(new { error = "invalid_token" });

        var token = authHeader["Bearer ".Length..];
        var result = await _oauthService.GetUserInfoAsync(token);

        if (!result.Success)
            return Json(new { error = result.Error });

        return Json(result.Claims);
    }

    // ─── Revocation Endpoint ────────────────────────────────────────

    [HttpPost("/revoke")]
    [IgnoreAntiforgeryToken]
    public async Task<IActionResult> Revoke(string token, string? token_type_hint = null)
    {
        await _oauthService.RevokeTokenAsync(token, token_type_hint);
        return Ok();
    }

    // ─── PassKey Endpoints ──────────────────────────────────────────

    [HttpPost("/passkey/register/options")]
    [IgnoreAntiforgeryToken]
    public async Task<IActionResult> PassKeyRegisterOptions([FromBody] PassKeyRegisterOptionsRequest request)
    {
        var options = await _passKeyService.CreateRegistrationOptionsAsync(request.UserId, request.UserName);
        return Json(options);
    }

    [HttpPost("/passkey/register/complete")]
    [IgnoreAntiforgeryToken]
    public async Task<IActionResult> PassKeyRegisterComplete([FromBody] PassKeyRegistrationResponse response)
    {
        var userId = GetCurrentUserId();
        if (userId == null) return Json(new { error = "unauthorized" });

        var success = await _passKeyService.CompleteRegistrationAsync(userId, response);
        return Json(new { success });
    }

    [HttpPost("/passkey/auth/options")]
    [IgnoreAntiforgeryToken]
    public async Task<IActionResult> PassKeyAuthOptions([FromBody] PassKeyAuthOptionsRequest? request)
    {
        var options = await _passKeyService.CreateAuthenticationOptionsAsync(request?.UserId);
        return Json(options);
    }

    [HttpPost("/passkey/auth/verify")]
    [IgnoreAntiforgeryToken]
    public async Task<IActionResult> PassKeyAuthVerify([FromBody] PassKeyAuthenticationResponse response)
    {
        var result = await _passKeyService.VerifyAuthenticationAsync(response);
        if (!result.Success)
            return Json(new { error = result.Error });

        // Issue tokens for the authenticated user
        var tokenResult = await _oauthService.ClientCredentialsAsync(
            "passkey-internal", "", "openid profile");

        return Json(new
        {
            success = true,
            userId = result.UserId,
            access_token = tokenResult.AccessToken,
        });
    }

    // ─── TOTP 2FA Endpoints ─────────────────────────────────────────

    [HttpPost("/2fa/setup")]
    [IgnoreAntiforgeryToken]
    public async Task<IActionResult> TotpSetup()
    {
        var userId = GetCurrentUserId();
        if (userId == null) return Json(new { error = "unauthorized" });

        var result = await _totpService.SetupAsync(userId, "Cepha");
        return Json(new
        {
            secret = result.SecretKey,
            qr_uri = result.QrCodeUri,
            recovery_codes = result.RecoveryCodes,
        });
    }

    [HttpPost("/2fa/verify-setup")]
    [IgnoreAntiforgeryToken]
    public async Task<IActionResult> TotpVerifySetup([FromBody] TotpVerifyRequest request)
    {
        var userId = GetCurrentUserId();
        if (userId == null) return Json(new { error = "unauthorized" });

        var success = await _totpService.VerifySetupAsync(userId, request.Code);
        return Json(new { success });
    }

    [HttpPost("/2fa/verify")]
    [IgnoreAntiforgeryToken]
    public async Task<IActionResult> TotpVerify([FromBody] TotpVerifyRequest request)
    {
        var userId = GetCurrentUserId();
        if (userId == null) return Json(new { error = "unauthorized" });

        var success = await _totpService.VerifyAsync(userId, request.Code);
        return Json(new { success });
    }

    [HttpPost("/2fa/recovery")]
    [IgnoreAntiforgeryToken]
    public async Task<IActionResult> TotpRecovery([FromBody] RecoveryCodeRequest request)
    {
        var userId = GetCurrentUserId();
        if (userId == null) return Json(new { error = "unauthorized" });

        var success = await _totpService.VerifyRecoveryCodeAsync(userId, request.Code);
        return Json(new { success });
    }

    // ─── Helpers ────────────────────────────────────────────────────

    private string? GetCurrentUserId()
    {
        // In Cepha WASM MVC, user identity comes from the session
        return HttpContext?.User?.FindFirst("sub")?.Value;
    }

    private string? GetAuthorizationHeader()
    {
        if (HttpContext?.Request?.Headers != null &&
            HttpContext.Request.Headers.TryGetValue("Authorization", out var value))
            return value;
        return null;
    }
}

// ─── View Models ────────────────────────────────────────────────────

public class LoginViewModel
{
    public string? ClientId { get; set; }
    public string? RedirectUri { get; set; }
    public string? ResponseType { get; set; }
    public string? Scope { get; set; }
    public string? State { get; set; }
    public string? Nonce { get; set; }
    public string? CodeChallenge { get; set; }
    public string? CodeChallengeMethod { get; set; }
    public string? ErrorMessage { get; set; }
}

public class PassKeyRegisterOptionsRequest
{
    public required string UserId { get; set; }
    public required string UserName { get; set; }
}

public class PassKeyAuthOptionsRequest
{
    public string? UserId { get; set; }
}

public class TotpVerifyRequest
{
    public required string Code { get; set; }
}

public class RecoveryCodeRequest
{
    public required string Code { get; set; }
}
