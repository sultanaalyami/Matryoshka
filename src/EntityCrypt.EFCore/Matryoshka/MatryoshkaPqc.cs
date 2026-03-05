using System.Security.Cryptography;

namespace EntityCrypt.EFCore.Matryoshka;

/// <summary>
/// إدارة مفاتيح ML-KEM (CRYSTALS-Kyber) لتشفير ما بعد الكم.
/// .NET 10 يدعم ML-KEM أصلياً عبر System.Security.Cryptography.MLKem.
/// 
/// <para>الاستخدام:</para>
/// <code>
/// // 1. توليد مفاتيح (مرة واحدة — احفظها بأمان)
/// var keys = MatryoshkaPqc.GenerateKeys();
/// 
/// // 2. إنشاء جلسة (مرة واحدة — احفظ الجلسة مع المفاتيح)
/// var session = MatryoshkaPqc.CreateSession(keys.PublicKey);
/// 
/// // 3. استخدام في Matryoshka
/// options.UseMatryoshka("key", m => m
///     .WithEncryptionType(MatryoshkaEncryptionType.Hybrid)
///     .WithPqcSession(keys.PrivateKey, session.KemCiphertext));
/// </code>
/// </summary>
#pragma warning disable SYSLIB5006 // ML-KEM is experimental in .NET 10
public static class MatryoshkaPqc
{
    /// <summary>
    /// توليد زوج مفاتيح ML-KEM-768 جديد (NIST Security Level 3).
    /// يجب تخزينها بأمان — فقدان المفتاح الخاص = فقدان البيانات المشفرة.
    /// </summary>
    public static PqcKeyPair GenerateKeys()
    {
        using var kem = MLKem.GenerateKey(MLKemAlgorithm.MLKem768);
        return new PqcKeyPair
        {
            PublicKey = kem.ExportEncapsulationKey(),
            PrivateKey = kem.ExportDecapsulationKey()
        };
    }

    /// <summary>
    /// إنشاء جلسة ML-KEM: تغليف مفتاح مشترك باستخدام المفتاح العمومي.
    /// الجلسة تُنشأ مرة واحدة وتُخزّن — KemCiphertext مطلوب لفك التشفير.
    /// </summary>
    public static PqcSession CreateSession(byte[] publicKey)
    {
        ArgumentNullException.ThrowIfNull(publicKey);

        using var kem = MLKem.ImportEncapsulationKey(MLKemAlgorithm.MLKem768, publicKey);
        kem.Encapsulate(out var kemCiphertext, out var sharedSecret);

        return new PqcSession
        {
            KemCiphertext = kemCiphertext,
            SharedSecret = sharedSecret
        };
    }

    /// <summary>
    /// استرداد المفتاح المشترك من جلسة محفوظة (عند بدء التطبيق).
    /// </summary>
    internal static byte[] RecoverSharedSecret(byte[] privateKey, byte[] kemCiphertext)
    {
        ArgumentNullException.ThrowIfNull(privateKey);
        ArgumentNullException.ThrowIfNull(kemCiphertext);

        using var kem = MLKem.ImportDecapsulationKey(MLKemAlgorithm.MLKem768, privateKey);
        return kem.Decapsulate(kemCiphertext);
    }

    /// <summary>
    /// اشتقاق مفتاح هجين: كلاسيكي (master key) + كمي (ML-KEM shared secret)
    /// </summary>
    internal static byte[] DeriveHybridKey(string masterKey, byte[] pqcSharedSecret)
    {
        var classicalBytes = System.Text.Encoding.UTF8.GetBytes(masterKey);
        var combined = new byte[classicalBytes.Length + pqcSharedSecret.Length];
        classicalBytes.CopyTo(combined, 0);
        pqcSharedSecret.CopyTo(combined, classicalBytes.Length);

        return HKDF.DeriveKey(
            HashAlgorithmName.SHA256, combined, 32,
            System.Text.Encoding.UTF8.GetBytes("Matryoshka.Hybrid.v1"),
            System.Text.Encoding.UTF8.GetBytes("hybrid-value-encryption"));
    }

    /// <summary>
    /// اشتقاق مفتاح ما بعد الكم: من ML-KEM shared secret فقط (بدون مفتاح كلاسيكي)
    /// </summary>
    internal static byte[] DerivePqcOnlyKey(byte[] pqcSharedSecret)
    {
        return HKDF.DeriveKey(
            HashAlgorithmName.SHA256, pqcSharedSecret, 32,
            System.Text.Encoding.UTF8.GetBytes("Matryoshka.PostQuantum.v1"),
            System.Text.Encoding.UTF8.GetBytes("pqc-value-encryption"));
    }
}
#pragma warning restore SYSLIB5006

/// <summary>
/// زوج مفاتيح ML-KEM
/// </summary>
public sealed class PqcKeyPair
{
    /// <summary>المفتاح العمومي (للتشفير/التغليف)</summary>
    public required byte[] PublicKey { get; init; }

    /// <summary>المفتاح الخاص (لفك التشفير — احفظه بأمان!)</summary>
    public required byte[] PrivateKey { get; init; }
}

/// <summary>
/// جلسة ML-KEM: تحتوي على المفتاح المشترك ونص التغليف
/// </summary>
public sealed class PqcSession
{
    /// <summary>نص التغليف (يُخزّن مع البيانات المشفرة)</summary>
    public required byte[] KemCiphertext { get; init; }

    /// <summary>المفتاح المشترك المُشتق (يُستخدم لاشتقاق مفاتيح التشفير)</summary>
    public required byte[] SharedSecret { get; init; }
}
