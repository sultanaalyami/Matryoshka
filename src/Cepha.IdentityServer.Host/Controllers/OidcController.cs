using Cepha.IdentityServer.Security;
using Cepha.IdentityServer.Services;
using Cepha.IdentityServer.Controllers;
using Microsoft.AspNetCore.Mvc;

namespace Cepha.IdentityServer.Host.Controllers;

/// <summary>
/// ASP.NET Core adapter for OAuth2/OIDC endpoints.
/// All auth endpoints are protected by ThreatDetection (brute force, stuffing, abuse).
/// </summary>
[ApiController]
public class OidcController : ControllerBase
{
    private readonly IOAuthService _oauth;
    private readonly IPassKeyService _passKey;
    private readonly ITotpService _totp;
    private readonly ISigningKeyProvider _signing;
    private readonly IThreatDetectionService _threats;
    private readonly IIncidentNotifier _incident;

    public OidcController(
        IOAuthService oauth, IPassKeyService passKey,
        ITotpService totp, ISigningKeyProvider signing,
        IThreatDetectionService threats, IIncidentNotifier incident)
    {
        _oauth = oauth;
        _passKey = passKey;
        _totp = totp;
        _signing = signing;
        _threats = threats;
        _incident = incident;
    }

    private string? GetClientIp() =>
        HttpContext.Connection.RemoteIpAddress?.ToString();

    private string? GetUserAgent() =>
        Request.Headers.UserAgent.ToString();

    /// <summary>Check if the caller is currently blocked. Returns 403 if blocked.</summary>
    private IActionResult? CheckThreatBlock(string? clientId = null, string? userId = null)
    {
        var verdict = _threats.EvaluateThreat(GetClientIp(), clientId, userId);
        if (verdict.IsBlocked)
        {
            Response.Headers["X-Block-Expires"] = verdict.BlockExpiresAt?.ToString("O") ?? "";
            return StatusCode(403, new
            {
                error = "access_denied",
                error_description = "Request blocked due to security policy",
                block_expires = verdict.BlockExpiresAt
            });
        }
        return null;
    }

    /// <summary>Record auth attempt for threat detection.</summary>
    private Task RecordAttemptAsync(string eventType, string? clientId, string? userId, bool success, string? failureReason = null)
        => _threats.RecordAuthAttemptAsync(new AuthAttempt
        {
            EventType = eventType,
            IpAddress = GetClientIp(),
            ClientId = clientId,
            UserId = userId,
            UserAgent = GetUserAgent(),
            Success = success,
            FailureReason = failureReason
        });

    [HttpGet("/.well-known/openid-configuration")]
    public IActionResult Discovery() => Ok(_oauth.GetDiscoveryDocument());

    [HttpGet("/.well-known/jwks.json")]
    public async Task<IActionResult> Jwks() => Ok(await _signing.GetPublicJwksAsync());

    [HttpGet("/authorize")]
    public async Task<IActionResult> Authorize(
        string client_id, string redirect_uri, string response_type, string scope,
        string? state = null, string? nonce = null,
        string? code_challenge = null, string? code_challenge_method = null)
    {
        // Check threat block before processing
        var blocked = CheckThreatBlock(client_id);
        if (blocked != null) return blocked;

        var result = await _oauth.AuthorizeAsync(new AuthorizeRequest
        {
            ClientId = client_id, RedirectUri = redirect_uri,
            ResponseType = response_type, Scope = scope,
            State = state, Nonce = nonce,
            CodeChallenge = code_challenge, CodeChallengeMethod = code_challenge_method,
            SubjectId = User.FindFirst("sub")?.Value,
        });

        await RecordAttemptAsync("authorize", client_id, User.FindFirst("sub")?.Value, result.Success, result.Error);

        if (result.Success && result.RedirectUri != null) return Redirect(result.RedirectUri);
        if (result.Error != null) return BadRequest(new { error = result.Error, error_description = result.ErrorDescription });
        return Ok(new { requires_login = true, client_id, redirect_uri, response_type, scope });
    }

    [HttpPost("/token")]
    public async Task<IActionResult> Token(
        [FromForm] string grant_type, [FromForm] string? client_id = null,
        [FromForm] string? client_secret = null, [FromForm] string? code = null,
        [FromForm] string? redirect_uri = null, [FromForm] string? code_verifier = null,
        [FromForm] string? refresh_token = null, [FromForm] string? scope = null)
    {
        // Check threat block BEFORE processing token request
        var blocked = CheckThreatBlock(client_id);
        if (blocked != null) return blocked;

        TokenResult result = grant_type switch
        {
            "authorization_code" when client_id != null && code != null && redirect_uri != null =>
                await _oauth.ExchangeCodeAsync(new CodeExchangeRequest
                { ClientId = client_id, ClientSecret = client_secret, Code = code, RedirectUri = redirect_uri, CodeVerifier = code_verifier }),
            "client_credentials" when client_id != null && client_secret != null && scope != null =>
                await _oauth.ClientCredentialsAsync(client_id, client_secret, scope),
            "refresh_token" when client_id != null && refresh_token != null =>
                await _oauth.RefreshTokenAsync(client_id, refresh_token),
            _ => new TokenResult { Success = false, Error = grant_type is "authorization_code" or "client_credentials" or "refresh_token" ? "invalid_request" : "unsupported_grant_type" }
        };

        // Record auth attempt for threat detection
        await RecordAttemptAsync("token_request", client_id, null, result.Success, result.Error);

        if (!result.Success)
        {
            // Notify on repeated failures (high severity)
            var verdict = _threats.EvaluateThreat(GetClientIp(), client_id, null);
            if (verdict.Level >= ThreatLevel.High && _incident != null)
            {
                await _incident.NotifyAsync(new SecurityIncident
                {
                    Type = "auth_failure_escalation",
                    Severity = IncidentSeverity.High,
                    Title = "Authentication Failure Escalation",
                    Description = $"Client {client_id} from IP {GetClientIp()} approaching block threshold. " +
                                  $"Grant type: {grant_type}. Warnings: {string.Join("; ", verdict.Warnings)}",
                    SourceIp = GetClientIp(),
                    ClientId = client_id
                });
            }

            return BadRequest(new { error = result.Error, error_description = result.ErrorDescription });
        }

        return Ok(new
        {
            access_token = result.AccessToken, token_type = result.TokenType,
            expires_in = result.ExpiresIn, refresh_token = result.RefreshToken,
            scope = result.Scope, id_token = result.IdToken,
        });
    }

    [HttpGet("/userinfo")]
    public async Task<IActionResult> UserInfo()
    {
        var auth = Request.Headers.Authorization.ToString();
        if (string.IsNullOrEmpty(auth) || !auth.StartsWith("Bearer ")) return Unauthorized(new { error = "invalid_token" });
        var result = await _oauth.GetUserInfoAsync(auth["Bearer ".Length..]);
        return result.Success ? Ok(result.Claims) : Unauthorized(new { error = result.Error });
    }

    [HttpPost("/revoke")]
    public async Task<IActionResult> Revoke([FromForm] string token, [FromForm] string? token_type_hint = null)
    {
        await _oauth.RevokeTokenAsync(token, token_type_hint);
        return Ok();
    }

    [HttpPost("/passkey/register/options")]
    public async Task<IActionResult> PassKeyRegisterOptions([FromBody] PassKeyRegisterOptionsRequest req)
    {
        var blocked = CheckThreatBlock(null, req.UserId);
        if (blocked != null) return blocked;
        return Ok(await _passKey.CreateRegistrationOptionsAsync(req.UserId, req.UserName));
    }

    [HttpPost("/passkey/register/complete")]
    public async Task<IActionResult> PassKeyRegisterComplete([FromBody] PassKeyRegistrationResponse resp)
    {
        var userId = User.FindFirst("sub")?.Value;
        if (userId == null) return Unauthorized();
        var blocked = CheckThreatBlock(null, userId);
        if (blocked != null) return blocked;
        return Ok(new { success = await _passKey.CompleteRegistrationAsync(userId, resp) });
    }

    [HttpPost("/passkey/auth/options")]
    public async Task<IActionResult> PassKeyAuthOptions([FromBody] PassKeyAuthOptionsRequest? req)
        => Ok(await _passKey.CreateAuthenticationOptionsAsync(req?.UserId));

    [HttpPost("/passkey/auth/verify")]
    public async Task<IActionResult> PassKeyAuthVerify([FromBody] PassKeyAuthenticationResponse resp)
    {
        var blocked = CheckThreatBlock();
        if (blocked != null) return blocked;

        var result = await _passKey.VerifyAuthenticationAsync(resp);

        await RecordAttemptAsync("passkey_auth", null, result.UserId, result.Success, result.Error);

        if (!result.Success) return BadRequest(new { error = result.Error });
        var tokenResult = await _oauth.ClientCredentialsAsync("passkey-internal", "", "openid profile");
        return Ok(new { success = true, userId = result.UserId, access_token = tokenResult.AccessToken });
    }

    [HttpPost("/2fa/setup")]
    public async Task<IActionResult> TotpSetup()
    {
        var userId = User.FindFirst("sub")?.Value;
        if (userId == null) return Unauthorized();
        var r = await _totp.SetupAsync(userId, "Cepha");
        return Ok(new { secret = r.SecretKey, qr_uri = r.QrCodeUri, recovery_codes = r.RecoveryCodes });
    }

    [HttpPost("/2fa/verify-setup")]
    public async Task<IActionResult> TotpVerifySetup([FromBody] TotpVerifyRequest req)
    {
        var userId = User.FindFirst("sub")?.Value;
        if (userId == null) return Unauthorized();
        return Ok(new { success = await _totp.VerifySetupAsync(userId, req.Code) });
    }

    [HttpPost("/2fa/verify")]
    public async Task<IActionResult> TotpVerify([FromBody] TotpVerifyRequest req)
    {
        var userId = User.FindFirst("sub")?.Value;
        if (userId == null) return Unauthorized();

        var blocked = CheckThreatBlock(null, userId);
        if (blocked != null) return blocked;

        var success = await _totp.VerifyAsync(userId, req.Code);

        await RecordAttemptAsync("2fa_verify", null, userId, success, success ? null : "invalid_totp_code");

        return Ok(new { success });
    }

    [HttpPost("/2fa/recovery")]
    public async Task<IActionResult> TotpRecovery([FromBody] RecoveryCodeRequest req)
    {
        var userId = User.FindFirst("sub")?.Value;
        if (userId == null) return Unauthorized();

        var blocked = CheckThreatBlock(null, userId);
        if (blocked != null) return blocked;

        var success = await _totp.VerifyRecoveryCodeAsync(userId, req.Code);

        await RecordAttemptAsync("2fa_recovery", null, userId, success, success ? null : "invalid_recovery_code");

        return Ok(new { success });
    }
}
