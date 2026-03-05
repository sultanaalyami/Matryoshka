using System;
using System.Security.Cryptography;

namespace EntityCrypt.Core.Encryption.PostQuantum;

/// <summary>
/// مزود تشفير هجين: Classical (AES-256) + Post-Quantum (ML-KEM)
/// .NET 10 مع دعم كامل لخوارزميات ما بعد الكم - تطبيق حقيقي
/// </summary>
public sealed class HybridEncryptionProvider : IDisposable
{
    private readonly AES256EncryptionProvider _classicalProvider;
    private readonly bool _isPqcAvailable;
    private readonly string _platformInfo;

    public HybridEncryptionProvider()
    {
        _classicalProvider = new AES256EncryptionProvider();
        _isPqcAvailable = CheckPqcAvailability();
        _platformInfo = GetPlatformInfo();
    }

    /// <summary>
    /// التحقق من توفر PQC في البيئة الحالية
    /// </summary>
    private static bool CheckPqcAvailability()
    {
        try
        {
            // .NET 10: تحقق من وجود ML-KEM الفعلي
            return MLKem.IsSupported;
        }
        catch
        {
            return false;
        }
    }

    /// <summary>
    /// معلومات المنصة والدعم
    /// </summary>
    private static string GetPlatformInfo()
    {
        var os = Environment.OSVersion;
        var netVer = Environment.Version;
        var is64 = Environment.Is64BitProcess;
        
        return $".NET {netVer} | OS: {os.Platform} {os.Version} | {(is64 ? "x64" : "x86")}";
    }

    /// <summary>
    /// تشفير هجين: Classical + PQC (ML-KEM الفعلي)
    /// </summary>
    public string EncryptHybrid(string plainText, string classicalKey, byte[]? pqcPublicKey = null)
    {
        // المرحلة 1: تشفير كلاسيكي (AES-256)
        var classicalEncrypted = _classicalProvider.Encrypt(plainText, classicalKey);

        // المرحلة 2: إذا PQC متاح ومفتاح عمومي موجود
        if (_isPqcAvailable && pqcPublicKey != null && pqcPublicKey.Length > 0)
        {
            try
            {
                using var mlkem = MLKem.ImportSubjectPublicKeyInfo(pqcPublicKey);
                
                // Encapsulate: توليد shared secret + ciphertext
                byte[] ciphertext = new byte[1088]; // ML-KEM-768 ciphertext size
                byte[] sharedSecret = new byte[32];  // Shared secret size
                mlkem.Encapsulate(ciphertext, sharedSecret);
                
                // اشتقاق مفتاح إضافي من shared secret
                var derivedKey = SHA256.HashData(sharedSecret);
                var derivedKeyBase64 = Convert.ToBase64String(derivedKey);
                
                // تشفير مرة أخرى بالمفتاح المشتق
                var pqcEncrypted = _classicalProvider.Encrypt(classicalEncrypted, derivedKeyBase64);
                
                // دمج ciphertext PQC مع البيانات المشفرة
                var pqcCiphertextBase64 = Convert.ToBase64String(ciphertext);
                var combined = $"MLKEM768:{pqcCiphertextBase64}:{pqcEncrypted}";
                
                return Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes(combined));
            }
            catch (Exception ex)
            {
                Console.WriteLine($"⚠️ PQC Encryption failed: {ex.Message}. Falling back to Classical.");
                return classicalEncrypted;
            }
        }

        return classicalEncrypted;
    }

    /// <summary>
    /// فك التشفير الهجين (ML-KEM الفعلي)
    /// </summary>
    public string DecryptHybrid(string cipherText, string classicalKey, byte[]? pqcPrivateKey = null)
    {
        string effectiveCipherText = cipherText;

        // المرحلة 1: محاولة كشف طبقة PQC
        if (_isPqcAvailable && pqcPrivateKey != null && pqcPrivateKey.Length > 0)
        {
            try
            {
                var raw = Convert.FromBase64String(cipherText);
                var decoded = System.Text.Encoding.UTF8.GetString(raw);

                if (decoded.StartsWith("MLKEM768:"))
                {
                    var parts = decoded.Split(':', 3);
                    if (parts.Length == 3)
                    {
                        var pqcCiphertext = Convert.FromBase64String(parts[1]);
                        var pqcEncrypted = parts[2];

                        using var mlkem = MLKem.ImportPkcs8PrivateKey(pqcPrivateKey);
                        
                        // Decapsulate: استرجاع shared secret
                        var sharedSecret = mlkem.Decapsulate(pqcCiphertext);
                        
                        // اشتقاق نفس المفتاح
                        var derivedKey = SHA256.HashData(sharedSecret);
                        var derivedKeyBase64 = Convert.ToBase64String(derivedKey);
                        
                        // فك التشفير بالمفتاح المشتق
                        effectiveCipherText = _classicalProvider.Decrypt(pqcEncrypted, derivedKeyBase64);
                    }
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"⚠️ PQC Decryption failed: {ex.Message}. Attempting Classical.");
            }
        }

        // المرحلة 2: فك التشفير الكلاسيكي
        return _classicalProvider.Decrypt(effectiveCipherText, classicalKey);
    }

    /// <summary>
    /// توليد زوج مفاتيح ML-KEM-768 حقيقي
    /// </summary>
    public (byte[] PublicKey, byte[] PrivateKey)? GenerateMlKemKeyPair()
    {
        if (!_isPqcAvailable)
            return null;

        try
        {
            using var mlkem = MLKem.GenerateKey(MLKemAlgorithm.MLKem768);
            var publicKey = mlkem.ExportSubjectPublicKeyInfo();
            var privateKey = mlkem.ExportPkcs8PrivateKey();
            return (publicKey, privateKey);
        }
        catch (Exception ex)
        {
            Console.WriteLine($"⚠️ ML-KEM KeyGen failed: {ex.Message}");
            return null;
        }
    }

    /// <summary>
    /// Encapsulate فقط (لقياس الأداء)
    /// </summary>
    public (byte[] Ciphertext, byte[] SharedSecret)? Encapsulate(byte[] publicKey)
    {
        if (!_isPqcAvailable)
            return null;

        try
        {
            using var mlkem = MLKem.ImportSubjectPublicKeyInfo(publicKey);
            byte[] ciphertext = new byte[1088]; // ML-KEM-768
            byte[] sharedSecret = new byte[32];
            mlkem.Encapsulate(ciphertext, sharedSecret);
            return (ciphertext, sharedSecret);
        }
        catch
        {
            return null;
        }
    }

    /// <summary>
    /// Decapsulate فقط (لقياس الأداء)
    /// </summary>
    public byte[]? Decapsulate(byte[] ciphertext, byte[] privateKey)
    {
        if (!_isPqcAvailable)
            return null;

        try
        {
            using var mlkem = MLKem.ImportPkcs8PrivateKey(privateKey);
            return mlkem.Decapsulate(ciphertext);
        }
        catch
        {
            return null;
        }
    }

    /// <summary>
    /// معلومات الدعم
    /// </summary>
    public PqcSupportInfo GetSupportInfo()
    {
        return new PqcSupportInfo
        {
            IsPqcAvailable = _isPqcAvailable,
            PlatformInfo = _platformInfo,
            SupportedAlgorithms = _isPqcAvailable
                ? new[] { "ML-KEM-768", "ML-KEM-1024", "ML-DSA-65", "ML-DSA-87", "SLH-DSA-128", "SLH-DSA-192" }
                : Array.Empty<string>(),
            RecommendedMode = _isPqcAvailable ? "Hybrid (Classical + PQC)" : "Classical Only",
            DotNetVersion = Environment.Version.ToString(),
            IsSimulation = false
        };
    }

    public void Dispose()
    {
        _classicalProvider?.Dispose();
        GC.SuppressFinalize(this);
    }
}

/// <summary>
/// معلومات دعم PQC
/// </summary>
public sealed class PqcSupportInfo
{
    public bool IsPqcAvailable { get; init; }
    public string PlatformInfo { get; init; } = string.Empty;
    public string[] SupportedAlgorithms { get; init; } = Array.Empty<string>();
    public string RecommendedMode { get; init; } = string.Empty;
    public string DotNetVersion { get; init; } = string.Empty;
    public bool IsSimulation { get; init; } = false;

    public void PrintReport()
    {
        Console.WriteLine("╔══════════════════════════════════════════════════════════╗");
        Console.WriteLine("║  Post-Quantum Cryptography (PQC) Support Report - .NET 10║");
        Console.WriteLine("╚══════════════════════════════════════════════════════════╝");
        Console.WriteLine();
        Console.WriteLine($"🔐 PQC Available: {(IsPqcAvailable ? "✅ YES" : "❌ NO (Classical only)")}");
        Console.WriteLine($"🖥️  Platform: {PlatformInfo}");
        Console.WriteLine($"📦 .NET Version: {DotNetVersion}");
        Console.WriteLine($"⚙️  Recommended Mode: {RecommendedMode}");
        Console.WriteLine($"🧪 Mode: {(IsSimulation ? "SIMULATION" : "REAL ML-KEM APIs")}");
        Console.WriteLine();
        
        if (SupportedAlgorithms.Length > 0)
        {
            Console.WriteLine("🔑 Supported PQC Algorithms (NIST Standards):");
            foreach (var algo in SupportedAlgorithms)
            {
                var fips = algo.StartsWith("ML-KEM") ? "FIPS 203" 
                          : algo.StartsWith("ML-DSA") ? "FIPS 204"
                          : algo.StartsWith("SLH-DSA") ? "FIPS 205"
                          : "Unknown";
                Console.WriteLine($"   • {algo,-20} ({fips})");
            }
        }
        else
        {
            Console.WriteLine("ℹ️  Upgrade to .NET 10+ for PQC support");
            Console.WriteLine("   Currently using Classical cryptography (AES-256 + SHA-256)");
        }
        
        Console.WriteLine();
        Console.WriteLine("═══════════════════════════════════════════════════════════");
    }
}
