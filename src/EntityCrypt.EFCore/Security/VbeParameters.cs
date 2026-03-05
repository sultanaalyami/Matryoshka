using System.Security.Cryptography;
using System.Text;

namespace EntityCrypt.EFCore.Security; // 🔥 Fixed namespace

/// <summary>
/// معاملات Vᵝε (Vector Space with Error Distribution)
/// مبنية على معايير NIST PQC (CRYSTALS-Kyber)
/// </summary>
public sealed record VbeParameters
{
    /// <summary>
    /// n - بُعد المتجه (Vector Dimension)
    /// </summary>
    public int Dimension { get; init; }
    
    /// <summary>
    /// q - المعامل (Modulus)
    /// </summary>
    public int Modulus { get; init; }
    
    /// <summary>
    /// β - حد الخطأ (Error Bound)
    /// β = σ√(2π·e)
    /// </summary>
    public double ErrorBound { get; init; }
    
    /// <summary>
    /// ε - احتمال الفشل الأمني (Failure Probability)
    /// </summary>
    public double FailureProbability { get; init; }
    
    /// <summary>
    /// k - Module Rank
    /// </summary>
    public int ModuleRank { get; init; }
    
    /// <summary>
    /// η₁ - Secret Error Distribution Parameter
    /// </summary>
    public int SecretErrorParam { get; init; }
    
    /// <summary>
    /// η₂ - Encryption Error Distribution Parameter
    /// </summary>
    public int EncryptionErrorParam { get; init; }

    /// <summary>
    /// حساب مستوى الأمان (Security Level in bits)
    /// Security ≈ n·log₂(q/β)
    /// </summary>
    public int SecurityLevelBits => (int)Math.Floor(
        Dimension * Math.Log2(Modulus / ErrorBound)
    );

    /// <summary>
    /// التحقق من صحة المعاملات
    /// </summary>
    public bool IsValid()
    {
        return Dimension > 0 &&
               Modulus > 0 &&
               ErrorBound > 0 &&
               FailureProbability > 0 && FailureProbability < 1 &&
               SecurityLevelBits >= 128; // الحد الأدنى للأمان
    }

    /// <summary>
    /// Kyber-512 (NIST Security Level 1)
    /// مقاوم لهجمات الحواسيب الكمية بمستوى أمان 128-bit
    /// </summary>
    public static VbeParameters Kyber512 => new()
    {
        Dimension = 256,
        Modulus = 3329,
        ErrorBound = 2.5,
        FailureProbability = Math.Pow(2, -139),
        ModuleRank = 2,
        SecretErrorParam = 3,
        EncryptionErrorParam = 2
    };

    /// <summary>
    /// Kyber-768 (NIST Security Level 3)
    /// مقاوم لهجمات الحواسيب الكمية بمستوى أمان 192-bit
    /// </summary>
    public static VbeParameters Kyber768 => new()
    {
        Dimension = 256,
        Modulus = 3329,
        ErrorBound = 2.0,
        FailureProbability = Math.Pow(2, -164),
        ModuleRank = 3,
        SecretErrorParam = 2,
        EncryptionErrorParam = 2
    };

    /// <summary>
    /// Kyber-1024 (NIST Security Level 5)
    /// مقاوم لهجمات الحواسيب الكمية بمستوى أمان 256-bit
    /// </summary>
    public static VbeParameters Kyber1024 => new()
    {
        Dimension = 256,
        Modulus = 3329,
        ErrorBound = 2.0,
        FailureProbability = Math.Pow(2, -174),
        ModuleRank = 4,
        SecretErrorParam = 2,
        EncryptionErrorParam = 2
    };

    /// <summary>
    /// توليد مُعرّف فريد للمعاملات
    /// يُستخدم في Genesis Key
    /// </summary>
    public string GetParameterHash()
    {
        var input = $"Vᵝε|n={Dimension}|q={Modulus}|β={ErrorBound:F3}|ε={FailureProbability:E}|k={ModuleRank}";
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(input));
        return Convert.ToBase64String(hash);
    }

    public override string ToString()
    {
        return $"Vᵝε(n={Dimension}, q={Modulus}, β={ErrorBound:F2}, ε=2^{Math.Log2(FailureProbability):F0}, Security={SecurityLevelBits}-bit)";
    }
}

/// <summary>
/// مستويات الأمان NIST
/// </summary>
public enum NistSecurityLevel
{
    /// <summary>
    /// Level 1: مكافئ لـ AES-128
    /// </summary>
    Level1_AES128 = 128,
    
    /// <summary>
    /// Level 3: مكافئ لـ AES-192
    /// </summary>
    Level3_AES192 = 192,
    
    /// <summary>
    /// Level 5: مكافئ لـ AES-256
    /// </summary>
    Level5_AES256 = 256
}
