using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace EntityCrypt.Core.Encryption;

/// <summary>
/// مزود تشفير AES-256-CBC بدون تبعيات خارجية
/// يعمل في جميع البيئات بما فيها WASM والبيئات الخاملة
/// </summary>
public sealed class AES256EncryptionProvider : IDisposable
{
    private const int KeySize = 256;
    private const int BlockSize = 128;
    private const int IvSize = 16; // 128 bits

    private readonly bool _isWasm;

    public AES256EncryptionProvider()
    {
        _isWasm = OperatingSystem.IsBrowser();
    }

    /// <summary>
    /// تشفير نص باستخدام AES-256-CBC
    /// متوافق مع WASM والبيئات الخاملة
    /// </summary>
    public string Encrypt(string plainText, string key)
    {
        if (string.IsNullOrEmpty(plainText))
            return string.Empty;

        try
        {
            using var aes = CreateAes();
            
            // اشتقاق مفتاح من hash
            aes.Key = DeriveKeyFromHash(key);
            aes.GenerateIV();

            using var encryptor = aes.CreateEncryptor();
            var plainBytes = Encoding.UTF8.GetBytes(plainText);
            
            // استخدام MemoryStream لتجنب مشاكل WASM
            using var ms = new MemoryStream();
            
            // كتابة IV في البداية
            ms.Write(aes.IV, 0, aes.IV.Length);

            using (var cs = new CryptoStream(ms, encryptor, CryptoStreamMode.Write))
            {
                cs.Write(plainBytes, 0, plainBytes.Length);
                cs.FlushFinalBlock();
            }

            return Convert.ToBase64String(ms.ToArray());
        }
        catch (Exception ex)
        {
            throw new EncryptionException("فشل تشفير البيانات", ex);
        }
    }

    /// <summary>
    /// فك تشفير نص مشفر
    /// متوافق مع WASM والبيئات الخاملة
    /// </summary>
    public string Decrypt(string cipherText, string key)
    {
        if (string.IsNullOrEmpty(cipherText))
            return string.Empty;

        try
        {
            var buffer = Convert.FromBase64String(cipherText);

            using var aes = CreateAes();

            // اشتقاق المفتاح
            aes.Key = DeriveKeyFromHash(key);

            // استخراج IV من البداية
            var iv = new byte[IvSize];
            Array.Copy(buffer, 0, iv, 0, iv.Length);
            aes.IV = iv;

            using var decryptor = aes.CreateDecryptor();
            
            // البيانات المشفرة (بعد IV)
            var cipherLength = buffer.Length - iv.Length;
            
            using var ms = new MemoryStream(buffer, iv.Length, cipherLength);
            using var cs = new CryptoStream(ms, decryptor, CryptoStreamMode.Read);
            using var reader = new StreamReader(cs, Encoding.UTF8);
            
            return reader.ReadToEnd();
        }
        catch (Exception ex)
        {
            throw new EncryptionException("فشل فك تشفير البيانات", ex);
        }
    }

    /// <summary>
    /// إنشاء instance من Aes مع الإعدادات الصحيحة
    /// </summary>
    private Aes CreateAes()
    {
        var aes = Aes.Create();
        aes.KeySize = KeySize;
        aes.BlockSize = BlockSize;
        aes.Mode = CipherMode.CBC;
        aes.Padding = PaddingMode.PKCS7;
        
        return aes;
    }

    /// <summary>
    /// اشتقاق مفتاح 256-bit من hash
    /// يستخدم SHA-256 لضمان طول المفتاح الصحيح
    /// </summary>
    private static byte[] DeriveKeyFromHash(string hash)
    {
        var hashBytes = Encoding.UTF8.GetBytes(hash);
        return SHA256.HashData(hashBytes);
    }

    /// <summary>
    /// تشفير مع salt إضافي (للبيانات الحساسة جداً)
    /// </summary>
    public string EncryptWithSalt(string plainText, string key, byte[] salt)
    {
        ArgumentNullException.ThrowIfNull(salt);
        
        if (salt.Length < 8)
            throw new ArgumentException("Salt must be at least 8 bytes", nameof(salt));

        // دمج salt مع المفتاح
        using var sha512 = SHA512.Create();
        var keyBytes = Encoding.UTF8.GetBytes(key);
        var combined = new byte[keyBytes.Length + salt.Length];
        
        Buffer.BlockCopy(keyBytes, 0, combined, 0, keyBytes.Length);
        Buffer.BlockCopy(salt, 0, combined, keyBytes.Length, salt.Length);
        
        var derivedKey = sha512.ComputeHash(combined);
        var finalKey = Convert.ToBase64String(derivedKey);

        return Encrypt(plainText, finalKey);
    }

    public void Dispose()
    {
        GC.SuppressFinalize(this);
    }
}

/// <summary>
/// استثناء خاص بعمليات التشفير
/// </summary>
public class EncryptionException : Exception
{
    public EncryptionException(string message) : base(message) { }
    public EncryptionException(string message, Exception innerException) 
        : base(message, innerException) { }
}
