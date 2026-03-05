using System;
using System.Security.Cryptography;

namespace EntityCrypt.Core.Encryption;

/// <summary>
/// مولد أرقام عشوائية آمنة
/// يعمل في جميع البيئات بما فيها WASM والبيئات الخاملة
/// </summary>
public sealed class SecureRandomGenerator
{
    private readonly bool _isWasm;

    public SecureRandomGenerator()
    {
        _isWasm = OperatingSystem.IsBrowser();
    }

    /// <summary>
    /// توليد مفتاح Instance فريد
    /// </summary>
    public string GenerateInstanceKey()
    {
        var bytes = new byte[32]; // 256 bits
        using var rng = RandomNumberGenerator.Create();
        rng.GetBytes(bytes);
        
        return Convert.ToBase64String(bytes);
    }

    /// <summary>
    /// توليد مفتاح Instance بصيغة Hex
    /// </summary>
    public string GenerateInstanceKeyHex()
    {
        var bytes = new byte[16]; // 128 bits
        using var rng = RandomNumberGenerator.Create();
        rng.GetBytes(bytes);
        
        return Convert.ToHexString(bytes).ToLowerInvariant();
    }

    /// <summary>
    /// توليد Salt عشوائي
    /// </summary>
    public byte[] GenerateSalt(int length = 32)
    {
        if (length < 8)
            throw new ArgumentException("طول Salt يجب أن يكون 8 بايت على الأقل", nameof(length));

        var salt = new byte[length];
        using var rng = RandomNumberGenerator.Create();
        rng.GetBytes(salt);
        
        return salt;
    }

    /// <summary>
    /// توليد IV (Initialization Vector) لـ AES
    /// </summary>
    public byte[] GenerateIV()
    {
        var iv = new byte[16]; // AES block size
        using var rng = RandomNumberGenerator.Create();
        rng.GetBytes(iv);
        
        return iv;
    }

    /// <summary>
    /// توليد GUID آمن
    /// </summary>
    public Guid GenerateSecureGuid()
    {
        var bytes = new byte[16];
        using var rng = RandomNumberGenerator.Create();
        rng.GetBytes(bytes);
        
        return new Guid(bytes);
    }

    /// <summary>
    /// توليد رقم عشوائي آمن بين min و max
    /// </summary>
    public int GenerateSecureRandomInt(int min, int max)
    {
        if (min >= max)
            throw new ArgumentException("min يجب أن يكون أقل من max");

        var range = (long)max - min;
        var bytes = new byte[8];
        
        using var rng = RandomNumberGenerator.Create();
        rng.GetBytes(bytes);
        
        var randomValue = BitConverter.ToUInt64(bytes, 0);
        return min + (int)(randomValue % (ulong)range);
    }

    /// <summary>
    /// توليد نص عشوائي آمن بطول محدد
    /// </summary>
    public string GenerateSecureRandomString(int length, bool alphanumericOnly = true)
    {
        if (length <= 0)
            throw new ArgumentException("الطول يجب أن يكون أكبر من صفر", nameof(length));

        const string alphanumeric = "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789";
        const string allChars = alphanumeric + "!@#$%^&*()_+-=[]{}|;:,.<>?";

        var chars = alphanumericOnly ? alphanumeric : allChars;
        var result = new char[length];

        using var rng = RandomNumberGenerator.Create();
        var bytes = new byte[length];
        rng.GetBytes(bytes);

        for (int i = 0; i < length; i++)
        {
            result[i] = chars[bytes[i] % chars.Length];
        }

        return new string(result);
    }
}
