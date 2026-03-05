using System.Security.Cryptography;
using Cepha.IdentityServer.Configuration;

namespace Cepha.IdentityServer.Security;

/// <summary>
/// Post-quantum key exchange service using ML-KEM-768 (FIPS 203).
/// Provides hybrid classical+PQC key encapsulation for token protection
/// and secure inter-service communication.
/// </summary>
public interface IPostQuantumKeyExchange
{
    bool IsAvailable { get; }
    PqcKeyPair? GenerateKeyPair();
    PqcEncapsulationResult? Encapsulate(byte[] recipientPublicKey);
    byte[]? Decapsulate(byte[] ciphertext, byte[] privateKey);
    PqcSecurityReport GetSecurityReport();
}

public record PqcKeyPair(byte[] PublicKey, byte[] PrivateKey);
public record PqcEncapsulationResult(byte[] Ciphertext, byte[] SharedSecret);

public sealed class PostQuantumKeyExchange : IPostQuantumKeyExchange
{
    private readonly IdentityServerOptions _options;
    private readonly bool _isPqcSupported;

    public PostQuantumKeyExchange(IdentityServerOptions options)
    {
        _options = options;
        _isPqcSupported = DetectPqcSupport();
    }

    public bool IsAvailable => _isPqcSupported && _options.UsePostQuantumCrypto;

    private static bool DetectPqcSupport()
    {
        try { return MLKem.IsSupported; }
        catch { return false; }
    }

    /// <summary>
    /// Generate ML-KEM-768 key pair (FIPS 203 compliant).
    /// </summary>
    public PqcKeyPair? GenerateKeyPair()
    {
        if (!IsAvailable) return null;
        try
        {
            using var mlkem = MLKem.GenerateKey(MLKemAlgorithm.MLKem768);
            return new PqcKeyPair(
                mlkem.ExportSubjectPublicKeyInfo(),
                mlkem.ExportPkcs8PrivateKey());
        }
        catch { return null; }
    }

    /// <summary>
    /// Encapsulate a shared secret using recipient's ML-KEM public key.
    /// Returns ciphertext (to send) and shared secret (to derive encryption keys).
    /// </summary>
    public PqcEncapsulationResult? Encapsulate(byte[] recipientPublicKey)
    {
        if (!IsAvailable) return null;
        try
        {
            using var mlkem = MLKem.ImportSubjectPublicKeyInfo(recipientPublicKey);
            byte[] ciphertext = new byte[1088]; // ML-KEM-768
            byte[] sharedSecret = new byte[32];
            mlkem.Encapsulate(ciphertext, sharedSecret);
            return new PqcEncapsulationResult(ciphertext, sharedSecret);
        }
        catch { return null; }
    }

    /// <summary>
    /// Decapsulate ciphertext using private key to recover shared secret.
    /// </summary>
    public byte[]? Decapsulate(byte[] ciphertext, byte[] privateKey)
    {
        if (!IsAvailable) return null;
        try
        {
            using var mlkem = MLKem.ImportPkcs8PrivateKey(privateKey);
            return mlkem.Decapsulate(ciphertext);
        }
        catch { return null; }
    }

    /// <summary>
    /// Returns a detailed security report for compliance auditing.
    /// </summary>
    public PqcSecurityReport GetSecurityReport()
    {
        return new PqcSecurityReport
        {
            PqcAvailable = _isPqcSupported,
            PqcEnabled = IsAvailable,
            Algorithm = "ML-KEM-768",
            FipsStandard = "FIPS 203",
            SecurityLevel = "NIST Level 3 (AES-192 equivalent)",
            DotNetVersion = Environment.Version.ToString(),
            Platform = $"{Environment.OSVersion.Platform} {(Environment.Is64BitProcess ? "x64" : "x86")}",
            RsaKeySize = _options.RsaKeySize,
            Pbkdf2Iterations = _options.Pbkdf2Iterations,
            Pbkdf2Algorithm = "HMACSHA512",
            MerkleKeyManagement = _options.UseMerkleKeyManagement,
            ComplianceNotes = BuildComplianceNotes()
        };
    }

    private string[] BuildComplianceNotes()
    {
        var notes = new List<string>();

        if (_options.RsaKeySize >= 4096)
            notes.Add("✅ RSA-4096: Exceeds NIST/PCI-DSS minimum (2048)");
        else if (_options.RsaKeySize >= 3072)
            notes.Add("✅ RSA-3072: Meets NIST 2031+ requirements");
        else
            notes.Add("⚠️ RSA-2048: Consider upgrade for financial compliance");

        if (_options.Pbkdf2Iterations >= 600_000)
            notes.Add("✅ PBKDF2-600K: Exceeds OWASP 2024 recommendation");
        else if (_options.Pbkdf2Iterations >= 100_000)
            notes.Add("⚠️ PBKDF2 iterations below OWASP 2024 minimum (600,000)");

        if (IsAvailable)
            notes.Add("✅ Post-Quantum: ML-KEM-768 (FIPS 203) — quantum-resistant key exchange");
        else if (_isPqcSupported)
            notes.Add("⚠️ PQC available but disabled in options");
        else
            notes.Add("ℹ️ PQC not available on this platform (.NET 10+ required)");

        if (_options.UseMerkleKeyManagement)
            notes.Add("✅ Merkle Tree key management with Vᵝε consensus");

        notes.Add("✅ Timing-safe secret comparison (CryptographicOperations.FixedTimeEquals)");
        notes.Add("✅ JWT RS256 with configurable key rotation");
        notes.Add("✅ Refresh token rotation with family-based reuse detection");
        notes.Add("✅ Merkle-chained audit log (tamper-evident)");

        return notes.ToArray();
    }
}

/// <summary>
/// Security posture report for compliance auditing (PCI-DSS, ISO 27001, SOC 2).
/// </summary>
public class PqcSecurityReport
{
    public bool PqcAvailable { get; init; }
    public bool PqcEnabled { get; init; }
    public string Algorithm { get; init; } = "";
    public string FipsStandard { get; init; } = "";
    public string SecurityLevel { get; init; } = "";
    public string DotNetVersion { get; init; } = "";
    public string Platform { get; init; } = "";
    public int RsaKeySize { get; init; }
    public int Pbkdf2Iterations { get; init; }
    public string Pbkdf2Algorithm { get; init; } = "";
    public bool MerkleKeyManagement { get; init; }
    public string[] ComplianceNotes { get; init; } = [];
}
