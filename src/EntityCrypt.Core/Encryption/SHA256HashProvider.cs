using System;
using System.Security.Cryptography;
using System.Text;

namespace EntityCrypt.Core.Encryption;

/// <summary>
/// مزود Hash SHA-256 بدون تبعيات خارجية
/// يعمل في جميع البيئات بما فيها WASM والبيئات الخاملة
/// </summary>
public sealed class SHA256HashProvider
{
    private readonly bool _isWasm;

    public SHA256HashProvider()
    {
        _isWasm = OperatingSystem.IsBrowser();
    }

    /// <summary>
    /// حساب SHA-256 hash لنص
    /// </summary>
    public string ComputeHash(string input)
    {
        ArgumentException.ThrowIfNullOrEmpty(input, nameof(input));

        try
        {
            var bytes = Encoding.UTF8.GetBytes(input);
            var hashBytes = SHA256.HashData(bytes);
            
            return Convert.ToHexString(hashBytes).ToLowerInvariant();
        }
        catch (Exception ex)
        {
            throw new EncryptionException($"فشل حساب Hash: {ex.Message}", ex);
        }
    }

    /// <summary>
    /// حساب hash مع salt
    /// </summary>
    public string ComputeHashWithSalt(string input, byte[] salt)
    {
        ArgumentException.ThrowIfNullOrEmpty(input, nameof(input));
        ArgumentNullException.ThrowIfNull(salt);

        var inputBytes = Encoding.UTF8.GetBytes(input);
        var combined = new byte[inputBytes.Length + salt.Length];
        
        Buffer.BlockCopy(inputBytes, 0, combined, 0, inputBytes.Length);
        Buffer.BlockCopy(salt, 0, combined, inputBytes.Length, salt.Length);

        var hashBytes = SHA256.HashData(combined);
        return Convert.ToHexString(hashBytes).ToLowerInvariant();
    }

    /// <summary>
    /// التحقق من hash
    /// </summary>
    public bool VerifyHash(string input, string expectedHash)
    {
        var actualHash = ComputeHash(input);
        return string.Equals(actualHash, expectedHash, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// حساب HMAC-SHA256 (للتوقيعات)
    /// </summary>
    public string ComputeHMAC(string message, string key)
    {
        ArgumentException.ThrowIfNullOrEmpty(message, nameof(message));
        ArgumentException.ThrowIfNullOrEmpty(key, nameof(key));

        var keyBytes = Encoding.UTF8.GetBytes(key);
        var messageBytes = Encoding.UTF8.GetBytes(message);

        using var hmac = new HMACSHA256(keyBytes);
        var hashBytes = hmac.ComputeHash(messageBytes);
        
        return Convert.ToBase64String(hashBytes);
    }

    /// <summary>
    /// التحقق من HMAC
    /// </summary>
    public bool VerifyHMAC(string message, string key, string expectedHmac)
    {
        var actualHmac = ComputeHMAC(message, key);
        return string.Equals(actualHmac, expectedHmac, StringComparison.Ordinal);
    }

    /// <summary>
    /// حساب hash متسلسل (للسلاسل الهرمية)
    /// </summary>
    public string ComputeChainedHash(params string[] inputs)
    {
        if (inputs.Length == 0)
            throw new ArgumentException("يجب توفير مدخلات واحدة على الأقل", nameof(inputs));

        var combined = string.Join(":", inputs);
        return ComputeHash(combined);
    }
}
