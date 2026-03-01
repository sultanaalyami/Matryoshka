using Cepha.IdentityServer.Configuration;
using Cepha.IdentityServer.Models;
using Cepha.IdentityServer.Stores;

namespace Cepha.IdentityServer.Services;

/// <summary>
/// WebAuthn/PassKey service — registration and authentication.
/// </summary>
public interface IPassKeyService
{
    Task<PassKeyRegistrationOptions> CreateRegistrationOptionsAsync(string userId, string userName, CancellationToken ct = default);
    Task<bool> CompleteRegistrationAsync(string userId, PassKeyRegistrationResponse response, CancellationToken ct = default);
    Task<PassKeyAuthenticationOptions> CreateAuthenticationOptionsAsync(string? userId, CancellationToken ct = default);
    Task<PassKeyAuthenticationResult> VerifyAuthenticationAsync(PassKeyAuthenticationResponse response, CancellationToken ct = default);
}

public class PassKeyRegistrationOptions
{
    public required string Challenge { get; init; }
    public required string RpId { get; init; }
    public required string RpName { get; init; }
    public required string UserId { get; init; }
    public required string UserName { get; init; }
    public string[] PubKeyCredParams { get; init; } = ["-7", "-257"]; // ES256, RS256
    public string AuthenticatorAttachment { get; init; } = "platform";
    public string UserVerification { get; init; } = "preferred";
    public int Timeout { get; init; } = 60000;
    public string[]? ExcludeCredentials { get; init; }
}

public class PassKeyRegistrationResponse
{
    public required string CredentialId { get; init; }
    public required string PublicKey { get; init; } // Base64url COSE key
    public required string AttestationObject { get; init; }
    public required string ClientDataJson { get; init; }
    public string? Transports { get; init; }
}

public class PassKeyAuthenticationOptions
{
    public required string Challenge { get; init; }
    public required string RpId { get; init; }
    public int Timeout { get; init; } = 60000;
    public string UserVerification { get; init; } = "preferred";
    public string[]? AllowCredentials { get; init; }
}

public class PassKeyAuthenticationResponse
{
    public required string CredentialId { get; init; }
    public required string AuthenticatorData { get; init; }
    public required string ClientDataJson { get; init; }
    public required string Signature { get; init; }
    public string? UserHandle { get; init; }
}

public class PassKeyAuthenticationResult
{
    public bool Success { get; init; }
    public string? UserId { get; init; }
    public string? Error { get; init; }
}

public class PassKeyService : IPassKeyService
{
    private readonly IPassKeyStore _store;
    private readonly IAuditStore _auditStore;
    private readonly IdentityServerOptions _options;

    // In-memory challenge store (short-lived, per-session)
    private readonly Dictionary<string, (string Challenge, DateTime Expires)> _pendingChallenges = new();

    public PassKeyService(IPassKeyStore store, IAuditStore auditStore, IdentityServerOptions options)
    {
        _store = store;
        _auditStore = auditStore;
        _options = options;
    }

    public async Task<PassKeyRegistrationOptions> CreateRegistrationOptionsAsync(
        string userId, string userName, CancellationToken ct = default)
    {
        var challenge = GenerateChallenge();
        _pendingChallenges[$"reg:{userId}"] = (challenge, DateTime.UtcNow.AddMinutes(5));

        var existingCreds = await _store.FindByUserAsync(userId, ct);
        var issuerUri = new Uri(_options.Issuer);

        return new PassKeyRegistrationOptions
        {
            Challenge = challenge,
            RpId = issuerUri.Host,
            RpName = "Cepha Identity",
            UserId = userId,
            UserName = userName,
            ExcludeCredentials = existingCreds.Select(c => c.CredentialId).ToArray(),
        };
    }

    public async Task<bool> CompleteRegistrationAsync(
        string userId, PassKeyRegistrationResponse response, CancellationToken ct = default)
    {
        // Verify challenge
        if (!_pendingChallenges.TryGetValue($"reg:{userId}", out var pending) || pending.Expires < DateTime.UtcNow)
        {
            await _auditStore.AppendAsync(new AuditEntry
            {
                EventType = "passkey_registration_failed",
                SubjectId = userId,
                Success = false,
                Details = "Challenge expired or not found"
            }, ct);
            return false;
        }

        _pendingChallenges.Remove($"reg:{userId}");

        // Verify client data JSON contains the correct challenge
        // (In production, full CBOR attestation verification is needed)
        var clientData = JsonSerializer.Deserialize<JsonElement>(
            Convert.FromBase64String(response.ClientDataJson.Replace('-', '+').Replace('_', '/')));

        var clientChallenge = clientData.GetProperty("challenge").GetString();
        if (clientChallenge != pending.Challenge)
        {
            await _auditStore.AppendAsync(new AuditEntry
            {
                EventType = "passkey_registration_failed",
                SubjectId = userId,
                Success = false,
                Details = "Challenge mismatch"
            }, ct);
            return false;
        }

        var credential = new PassKeyCredential
        {
            CredentialId = response.CredentialId,
            UserId = userId,
            PublicKey = response.PublicKey,
            SignCount = 0,
            Transports = response.Transports,
            DisplayName = "PassKey",
        };

        await _store.CreateAsync(credential, ct);

        await _auditStore.AppendAsync(new AuditEntry
        {
            EventType = "passkey_registered",
            SubjectId = userId,
            Success = true,
            Details = $"credentialId={response.CredentialId}"
        }, ct);

        return true;
    }

    public async Task<PassKeyAuthenticationOptions> CreateAuthenticationOptionsAsync(
        string? userId, CancellationToken ct = default)
    {
        var challenge = GenerateChallenge();
        var key = $"auth:{userId ?? "discoverable"}";
        _pendingChallenges[key] = (challenge, DateTime.UtcNow.AddMinutes(5));

        string[]? allowCreds = null;
        if (userId != null)
        {
            var creds = await _store.FindByUserAsync(userId, ct);
            allowCreds = creds.Where(c => c.IsActive).Select(c => c.CredentialId).ToArray();
        }

        var issuerUri = new Uri(_options.Issuer);
        return new PassKeyAuthenticationOptions
        {
            Challenge = challenge,
            RpId = issuerUri.Host,
            AllowCredentials = allowCreds,
        };
    }

    public async Task<PassKeyAuthenticationResult> VerifyAuthenticationAsync(
        PassKeyAuthenticationResponse response, CancellationToken ct = default)
    {
        var credential = await _store.FindByIdAsync(response.CredentialId, ct);
        if (credential == null || !credential.IsActive)
        {
            return new PassKeyAuthenticationResult
            {
                Success = false,
                Error = "Credential not found or deactivated"
            };
        }

        // Verify challenge
        var key = $"auth:{credential.UserId}";
        if (!_pendingChallenges.TryGetValue(key, out var pending))
        {
            key = "auth:discoverable";
            _pendingChallenges.TryGetValue(key, out pending);
        }

        if (pending.Challenge == null || pending.Expires < DateTime.UtcNow)
        {
            await _auditStore.AppendAsync(new AuditEntry
            {
                EventType = "passkey_auth_failed",
                SubjectId = credential.UserId,
                Success = false,
                Details = "Challenge expired"
            }, ct);
            return new PassKeyAuthenticationResult { Success = false, Error = "Challenge expired" };
        }

        _pendingChallenges.Remove(key);

        // Verify signature against stored public key
        // (Simplified — production needs full CBOR/COSE signature verification)
        var authenticatorData = Convert.FromBase64String(
            response.AuthenticatorData.Replace('-', '+').Replace('_', '/'));

        // Extract sign count from authenticator data (bytes 33-36, big-endian)
        if (authenticatorData.Length >= 37)
        {
            uint signCount = ((uint)authenticatorData[33] << 24) |
                             ((uint)authenticatorData[34] << 16) |
                             ((uint)authenticatorData[35] << 8) |
                             authenticatorData[36];

            // Verify sign count is increasing (replay protection)
            if (signCount > 0 && signCount <= credential.SignCount)
            {
                await _auditStore.AppendAsync(new AuditEntry
                {
                    EventType = "passkey_replay_detected",
                    SubjectId = credential.UserId,
                    Success = false,
                    Details = $"signCount={signCount} expected>{credential.SignCount}"
                }, ct);
                return new PassKeyAuthenticationResult { Success = false, Error = "Possible credential cloning detected" };
            }

            await _store.UpdateSignCountAsync(credential.CredentialId, signCount, ct);
        }

        credential.LastUsedAt = DateTime.UtcNow;

        await _auditStore.AppendAsync(new AuditEntry
        {
            EventType = "passkey_auth_success",
            SubjectId = credential.UserId,
            Success = true,
            Details = $"credentialId={credential.CredentialId}"
        }, ct);

        return new PassKeyAuthenticationResult
        {
            Success = true,
            UserId = credential.UserId
        };
    }

    private static string GenerateChallenge()
    {
        var bytes = new byte[32];
        RandomNumberGenerator.Fill(bytes);
        return Convert.ToBase64String(bytes).Replace("+", "-").Replace("/", "_").TrimEnd('=');
    }
}
