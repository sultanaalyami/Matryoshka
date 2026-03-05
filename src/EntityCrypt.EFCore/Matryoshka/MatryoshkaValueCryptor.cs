using System.Security.Cryptography;
using System.Text;

namespace EntityCrypt.EFCore.Matryoshka;

/// <summary>
/// محرك تشفير/فك تشفير القيم لـ Matryoshka.
/// يدعم AES-256, Hybrid, PostQuantum.
/// يضيف بادئة لتمييز القيم المشفرة عن العادية.
/// </summary>
internal static class MatryoshkaValueCryptor
{
    // بادئة تميز القيم المشفرة: MK{version}:{level}:{ciphertext}
    private const string Prefix = "MK1:";

    /// <summary>
    /// تشفير عشوائي — كل تشفير ينتج نتيجة مختلفة (الأكثر أماناً).
    /// نوع التشفير يحدد طريقة اشتقاق المفتاح:
    /// AES256 = كلاسيكي، Hybrid = كلاسيكي + ML-KEM، PostQuantum = ML-KEM فقط.
    /// </summary>
    internal static string Encrypt(string plainText, string masterKey, MatryoshkaEncryptionType encType, byte[]? pqcSharedSecret = null)
    {
        var level = (int)encType;
        var key = DeriveKeyByType(masterKey, encType, pqcSharedSecret);
        var encrypted = EncryptAes256WithKey(plainText, key);
        return $"{Prefix}{level}:{encrypted}";
    }

    /// <summary>
    /// تشفير حتمي — نفس المدخل + نفس المفتاح = نفس النتيجة دائماً.
    /// ضروري للحقول المفهرسة حتى تعمل الفهارس واستعلامات WHERE/UNIQUE.
    /// </summary>
    internal static string EncryptDeterministic(string plainText, string masterKey, MatryoshkaEncryptionType encType, byte[]? pqcSharedSecret = null)
    {
        var level = (int)encType;
        var key = DeriveKeyByType(masterKey, encType, pqcSharedSecret);
        var encrypted = EncryptAes256DeterministicWithKey(plainText, key);
        return $"{Prefix}{level}:{encrypted}";
    }

    /// <summary>
    /// فك تشفير قيمة
    /// </summary>
    /// <summary>
    /// فك تشفير قيمة — يقرأ مستوى التشفير من البادئة ويشتق المفتاح المناسب.
    /// </summary>
    internal static string Decrypt(string cipherText, string masterKey, byte[]? pqcSharedSecret = null)
    {
        if (!IsEncryptedValue(cipherText))
            return cipherText;

        // إزالة البادئة: MK1:{level}:{data}
        var withoutPrefix = cipherText[Prefix.Length..];
        var colonIndex = withoutPrefix.IndexOf(':');
        if (colonIndex < 0)
            throw new CryptographicException("Invalid Matryoshka encrypted format.");

        // قراءة مستوى التشفير من البيانات المشفرة
        var encType = (MatryoshkaEncryptionType)int.Parse(withoutPrefix[..colonIndex]);
        var data = withoutPrefix[(colonIndex + 1)..];
        var key = DeriveKeyByType(masterKey, encType, pqcSharedSecret);
        return DecryptAes256WithKey(data, key);
    }

    /// <summary>
    /// هل القيمة مشفرة بـ Matryoshka؟
    /// </summary>
    internal static bool IsEncryptedValue(string value)
    {
        return !string.IsNullOrEmpty(value) && value.StartsWith(Prefix, StringComparison.Ordinal);
    }

    #region AES-256-GCM Encryption

    private static string EncryptAes256WithKey(string plainText, byte[] key)
    {
        var nonce = new byte[AesGcm.NonceByteSizes.MaxSize]; // 12 bytes
        RandomNumberGenerator.Fill(nonce);

        var plainBytes = Encoding.UTF8.GetBytes(plainText);
        var cipherBytes = new byte[plainBytes.Length];
        var tag = new byte[AesGcm.TagByteSizes.MaxSize]; // 16 bytes

        using var aes = new AesGcm(key, AesGcm.TagByteSizes.MaxSize);
        aes.Encrypt(nonce, plainBytes, cipherBytes, tag);

        // nonce + tag + ciphertext → Base64
        var combined = new byte[nonce.Length + tag.Length + cipherBytes.Length];
        Buffer.BlockCopy(nonce, 0, combined, 0, nonce.Length);
        Buffer.BlockCopy(tag, 0, combined, nonce.Length, tag.Length);
        Buffer.BlockCopy(cipherBytes, 0, combined, nonce.Length + tag.Length, cipherBytes.Length);

        return Convert.ToBase64String(combined);
    }

    private static string DecryptAes256WithKey(string base64CipherText, byte[] key)
    {
        var combined = Convert.FromBase64String(base64CipherText);

        var nonceSize = AesGcm.NonceByteSizes.MaxSize;
        var tagSize = AesGcm.TagByteSizes.MaxSize;

        if (combined.Length < nonceSize + tagSize)
            throw new CryptographicException("Invalid encrypted data length.");

        var nonce = combined.AsSpan(0, nonceSize);
        var tag = combined.AsSpan(nonceSize, tagSize);
        var cipherBytes = combined.AsSpan(nonceSize + tagSize);

        var plainBytes = new byte[cipherBytes.Length];

        using var aes = new AesGcm(key, tagSize);
        aes.Decrypt(nonce, cipherBytes, tag, plainBytes);

        return Encoding.UTF8.GetString(plainBytes);
    }

    /// <summary>
    /// تشفير AES-256-GCM حتمي: nonce مشتق من HMAC(key, plaintext)
    /// نفس المدخل → نفس nonce → نفس النتيجة (مطلوب للفهارس)
    /// </summary>
    private static string EncryptAes256DeterministicWithKey(string plainText, byte[] key)
    {

        // Nonce حتمي: مشتق من المفتاح + النص الأصلي
        var plainBytes = Encoding.UTF8.GetBytes(plainText);
        var nonceSource = HMACSHA256.HashData(key, plainBytes);
        var nonce = nonceSource.AsSpan(0, AesGcm.NonceByteSizes.MaxSize).ToArray(); // 12 bytes

        var cipherBytes = new byte[plainBytes.Length];
        var tag = new byte[AesGcm.TagByteSizes.MaxSize]; // 16 bytes

        using var aes = new AesGcm(key, AesGcm.TagByteSizes.MaxSize);
        aes.Encrypt(nonce, plainBytes, cipherBytes, tag);

        // نفس التنسيق: nonce + tag + ciphertext → Base64 (فك التشفير موحد)
        var combined = new byte[nonce.Length + tag.Length + cipherBytes.Length];
        Buffer.BlockCopy(nonce, 0, combined, 0, nonce.Length);
        Buffer.BlockCopy(tag, 0, combined, nonce.Length, tag.Length);
        Buffer.BlockCopy(cipherBytes, 0, combined, nonce.Length + tag.Length, cipherBytes.Length);

        return Convert.ToBase64String(combined);
    }

    /// <summary>
    /// اشتقاق مفتاح 256-bit حسب نوع التشفير:
    /// AES256 = HKDF(masterKey) — كلاسيكي
    /// Hybrid = HKDF(masterKey + pqcSharedSecret) — كلاسيكي + مقاوم للكم
    /// PostQuantum = HKDF(pqcSharedSecret) — مقاوم للكم فقط
    /// </summary>
    private static byte[] DeriveKeyByType(string masterKey, MatryoshkaEncryptionType encType, byte[]? pqcSharedSecret)
    {
        return encType switch
        {
            MatryoshkaEncryptionType.AES256 => DeriveClassicalKey(masterKey),
            MatryoshkaEncryptionType.Hybrid => pqcSharedSecret != null
                ? MatryoshkaPqc.DeriveHybridKey(masterKey, pqcSharedSecret)
                : DeriveClassicalKey(masterKey), // fallback if no PQC keys
            MatryoshkaEncryptionType.PostQuantum => pqcSharedSecret != null
                ? MatryoshkaPqc.DerivePqcOnlyKey(pqcSharedSecret)
                : throw new InvalidOperationException(
                    "PostQuantum encryption requires PQC keys. Call WithPqcSession() in UseMatryoshka options."),
            _ => DeriveClassicalKey(masterKey)
        };
    }

    private static byte[] DeriveClassicalKey(string masterKey)
    {
        var ikm = Encoding.UTF8.GetBytes(masterKey);
        var salt = Encoding.UTF8.GetBytes("Matryoshka.AES256.v1");
        return HKDF.DeriveKey(HashAlgorithmName.SHA256, ikm, 32, salt,
            Encoding.UTF8.GetBytes("matryoshka-value-encryption"));
    }

    #endregion
}
