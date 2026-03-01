using Cepha.IdentityServer.Configuration;
using Cepha.IdentityServer.Models;
using Cepha.IdentityServer.Stores;
using Microsoft.AspNetCore.Cryptography.KeyDerivation;

namespace Cepha.IdentityServer.Services;

/// <summary>
/// TOTP (Time-based One-Time Password) service for two-factor authentication.
/// RFC 6238 compliant with HMAC-SHA1 and configurable time step.
/// </summary>
public interface ITotpService
{
    Task<TotpSetupResult> SetupAsync(string userId, string issuerLabel, CancellationToken ct = default);
    Task<bool> VerifyAsync(string userId, string code, CancellationToken ct = default);
    Task<bool> VerifySetupAsync(string userId, string code, CancellationToken ct = default);
    Task DisableAsync(string userId, CancellationToken ct = default);
    Task<string[]> GenerateRecoveryCodesAsync(string userId, CancellationToken ct = default);
    Task<bool> VerifyRecoveryCodeAsync(string userId, string code, CancellationToken ct = default);
    bool IsEnabled(string userId);
}

public class TotpSetupResult
{
    public required string SecretKey { get; init; }
    public required string QrCodeUri { get; init; }
    public required string[] RecoveryCodes { get; init; }
}

public class TotpService : ITotpService
{
    private readonly ITotpStore _store;
    private readonly IAuditStore _auditStore;
    private readonly IdentityServerOptions _options;
    private readonly HashSet<string> _enabledUsers = new();

    public TotpService(ITotpStore store, IAuditStore auditStore, IdentityServerOptions options)
    {
        _store = store;
        _auditStore = auditStore;
        _options = options;
    }

    public async Task<TotpSetupResult> SetupAsync(string userId, string issuerLabel, CancellationToken ct = default)
    {
        // Generate 160-bit TOTP secret (RFC 4226 minimum)
        var secretBytes = new byte[20];
        RandomNumberGenerator.Fill(secretBytes);
        var secretBase32 = Base32Encode(secretBytes);

        var device = new TotpDevice
        {
            UserId = userId,
            SecretKey = secretBase32,
            Label = issuerLabel,
            IsVerified = false,
        };

        await _store.CreateAsync(device, ct);

        // Generate otpauth URI for QR code
        var uri = $"otpauth://totp/{Uri.EscapeDataString(issuerLabel)}:{userId}?secret={secretBase32}&issuer={Uri.EscapeDataString(issuerLabel)}&algorithm=SHA1&digits=6&period={_options.TotpTimeStepSeconds}";

        // Generate recovery codes
        var recoveryCodes = await GenerateRecoveryCodesAsync(userId, ct);

        await _auditStore.AppendAsync(new AuditEntry
        {
            EventType = "totp_setup_initiated",
            SubjectId = userId,
            Success = true,
        }, ct);

        return new TotpSetupResult
        {
            SecretKey = secretBase32,
            QrCodeUri = uri,
            RecoveryCodes = recoveryCodes,
        };
    }

    public async Task<bool> VerifySetupAsync(string userId, string code, CancellationToken ct = default)
    {
        var device = await _store.FindActiveByUserAsync(userId, ct);
        if (device == null || device.IsVerified) return false;

        if (!ValidateCode(device.SecretKey, code))
        {
            await _auditStore.AppendAsync(new AuditEntry
            {
                EventType = "totp_setup_verification_failed",
                SubjectId = userId,
                Success = false,
            }, ct);
            return false;
        }

        await _store.VerifyDeviceAsync(device.Id, ct);
        _enabledUsers.Add(userId);

        await _auditStore.AppendAsync(new AuditEntry
        {
            EventType = "totp_enabled",
            SubjectId = userId,
            Success = true,
        }, ct);

        return true;
    }

    public async Task<bool> VerifyAsync(string userId, string code, CancellationToken ct = default)
    {
        var device = await _store.FindActiveByUserAsync(userId, ct);
        if (device == null || !device.IsVerified) return false;

        var isValid = ValidateCode(device.SecretKey, code);

        await _auditStore.AppendAsync(new AuditEntry
        {
            EventType = isValid ? "totp_verified" : "totp_verification_failed",
            SubjectId = userId,
            Success = isValid,
        }, ct);

        return isValid;
    }

    public async Task DisableAsync(string userId, CancellationToken ct = default)
    {
        var device = await _store.FindActiveByUserAsync(userId, ct);
        if (device != null)
        {
            await _store.DeactivateAsync(device.Id, ct);
            _enabledUsers.Remove(userId);

            await _auditStore.AppendAsync(new AuditEntry
            {
                EventType = "totp_disabled",
                SubjectId = userId,
                Success = true,
            }, ct);
        }
    }

    public async Task<string[]> GenerateRecoveryCodesAsync(string userId, CancellationToken ct = default)
    {
        var codes = new string[_options.RecoveryCodeCount];
        var recoveryRecords = new List<RecoveryCode>();

        for (int i = 0; i < codes.Length; i++)
        {
            var codeBytes = new byte[5]; // 10 hex chars
            RandomNumberGenerator.Fill(codeBytes);
            var code = BitConverter.ToString(codeBytes).Replace("-", "").ToLowerInvariant();
            // Format: XXXXX-XXXXX
            codes[i] = $"{code[..5]}-{code[5..]}";

            recoveryRecords.Add(new RecoveryCode
            {
                UserId = userId,
                CodeHash = HashRecoveryCode(codes[i]),
            });
        }

        await _store.CreateRecoveryCodesAsync(recoveryRecords, ct);
        return codes;
    }

    public async Task<bool> VerifyRecoveryCodeAsync(string userId, string code, CancellationToken ct = default)
    {
        var hash = HashRecoveryCode(code.Trim());
        var consumed = await _store.ConsumeRecoveryCodeAsync(userId, hash, ct);

        await _auditStore.AppendAsync(new AuditEntry
        {
            EventType = consumed ? "recovery_code_used" : "recovery_code_failed",
            SubjectId = userId,
            Success = consumed,
        }, ct);

        return consumed;
    }

    public bool IsEnabled(string userId) => _enabledUsers.Contains(userId);

    private bool ValidateCode(string base32Secret, string code)
    {
        if (code.Length != 6 || !int.TryParse(code, out _)) return false;

        var secretBytes = Base32Decode(base32Secret);
        var timeStep = _options.TotpTimeStepSeconds;
        var currentStep = DateTimeOffset.UtcNow.ToUnixTimeSeconds() / timeStep;

        // Check current step +/- tolerance
        for (int i = -_options.TotpToleranceSteps; i <= _options.TotpToleranceSteps; i++)
        {
            var step = currentStep + i;
            var stepBytes = BitConverter.GetBytes((long)step);
            if (BitConverter.IsLittleEndian) Array.Reverse(stepBytes);

            var hmac = System.Security.Cryptography.HMACSHA1.HashData(secretBytes, stepBytes);

            // Dynamic truncation (RFC 4226)
            var offset = hmac[^1] & 0x0F;
            var binary = ((hmac[offset] & 0x7F) << 24) |
                         ((hmac[offset + 1] & 0xFF) << 16) |
                         ((hmac[offset + 2] & 0xFF) << 8) |
                         (hmac[offset + 3] & 0xFF);

            var otp = (binary % 1_000_000).ToString("D6");

            if (CryptographicOperations.FixedTimeEquals(
                Encoding.UTF8.GetBytes(otp),
                Encoding.UTF8.GetBytes(code)))
            {
                return true;
            }
        }

        return false;
    }

    private static string HashRecoveryCode(string code)
    {
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(code.Replace("-", "").ToLowerInvariant()));
        return Convert.ToBase64String(hash);
    }

    // RFC 4648 Base32 encoding/decoding
    private static readonly char[] Base32Chars = "ABCDEFGHIJKLMNOPQRSTUVWXYZ234567".ToCharArray();

    private static string Base32Encode(byte[] data)
    {
        var sb = new StringBuilder((data.Length * 8 + 4) / 5);
        int buffer = 0, bitsLeft = 0;
        foreach (var b in data)
        {
            buffer = (buffer << 8) | b;
            bitsLeft += 8;
            while (bitsLeft >= 5)
            {
                bitsLeft -= 5;
                sb.Append(Base32Chars[(buffer >> bitsLeft) & 0x1F]);
            }
        }
        if (bitsLeft > 0)
            sb.Append(Base32Chars[(buffer << (5 - bitsLeft)) & 0x1F]);
        return sb.ToString();
    }

    private static byte[] Base32Decode(string base32)
    {
        base32 = base32.TrimEnd('=').ToUpperInvariant();
        var output = new byte[base32.Length * 5 / 8];
        int buffer = 0, bitsLeft = 0, index = 0;
        foreach (var c in base32)
        {
            var val = c >= 'A' && c <= 'Z' ? c - 'A' : c >= '2' && c <= '7' ? c - '2' + 26 : throw new FormatException($"Invalid base32 character: {c}");
            buffer = (buffer << 5) | val;
            bitsLeft += 5;
            if (bitsLeft >= 8)
            {
                bitsLeft -= 8;
                output[index++] = (byte)(buffer >> bitsLeft);
            }
        }
        return output[..index];
    }
}
