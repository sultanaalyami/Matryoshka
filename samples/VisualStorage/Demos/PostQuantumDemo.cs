using System;
using EntityCrypt.Core.Encryption;
using EntityCrypt.Core.Encryption.PostQuantum;

namespace VisualStorage.Demos;

/// <summary>
/// برنامج تجريبي لإظهار دعم Post-Quantum Cryptography
/// جاهز لـ .NET 10 مع دعم ML-KEM, ML-DSA, SLH-DSA
/// </summary>
class PostQuantumDemo
{
    public static void Run()
    {
        Console.Clear();
        Console.WriteLine("╔════════════════════════════════════════════════════════╗");
        Console.WriteLine("║  EntityCrypt - Post-Quantum Cryptography (PQC) Demo   ║");
        Console.WriteLine("║              Ready for .NET 10 & Beyond                ║");
        Console.WriteLine("╚════════════════════════════════════════════════════════╝");
        Console.WriteLine();

        // 1. التحقق من دعم PQC
        Console.WriteLine("🔍 Checking PQC Support...");
        using var hybridProvider = new HybridEncryptionProvider();
        var supportInfo = hybridProvider.GetSupportInfo();
        
        Console.WriteLine();
        supportInfo.PrintReport();

        // 2. اختبار التشفير الهجين
        Console.WriteLine();
        Console.WriteLine("🧪 Testing Hybrid Encryption...");
        Console.WriteLine("═══════════════════════════════════════════════════");
        Console.WriteLine();

        var testData = "بيانات سرية - يجب حمايتها من الحواسيب الكمية 🔐";
        Console.WriteLine($"📝 Original Data: {testData}");
        Console.WriteLine($"   Length: {testData.Length} characters");
        Console.WriteLine();

        // مفتاح كلاسيكي
        var classicalKey = new SecureRandomGenerator().GenerateInstanceKey();
        Console.WriteLine($"🔑 Classical Key: {classicalKey[..32]}...");
        Console.WriteLine();

        // تشفير
        Console.WriteLine("🔒 Encrypting with Hybrid Mode...");
        var encrypted = hybridProvider.EncryptHybrid(testData, classicalKey);
        Console.WriteLine($"✅ Encrypted: {encrypted[..Math.Min(80, encrypted.Length)]}...");
        Console.WriteLine($"   Size: {encrypted.Length} bytes");
        Console.WriteLine();

        // فك التشفير
        Console.WriteLine("🔓 Decrypting...");
        var decrypted = hybridProvider.DecryptHybrid(encrypted, classicalKey);
        Console.WriteLine($"✅ Decrypted: {decrypted}");
        Console.WriteLine();

        // التحقق
        var isValid = testData == decrypted;
        Console.WriteLine($"✔️  Verification: {(isValid ? "✅ PASS" : "❌ FAIL")}");
        Console.WriteLine();

        // 3. مقارنة الأحجام
        Console.WriteLine("📊 Size Comparison:");
        Console.WriteLine("═══════════════════════════════════════════════════");
        Console.WriteLine($"   Original:  {testData.Length,6} bytes");
        Console.WriteLine($"   Encrypted: {encrypted.Length,6} bytes");
        Console.WriteLine($"   Overhead:  {encrypted.Length - testData.Length,6} bytes ({(double)(encrypted.Length - testData.Length) / testData.Length * 100:F1}%)");
        Console.WriteLine();

        // 4. توصيات للإنتاج
        Console.WriteLine("💡 Production Recommendations:");
        Console.WriteLine("═══════════════════════════════════════════════════");
        
        if (supportInfo.IsPqcAvailable)
        {
            Console.WriteLine("✅ PQC is available - Use Hybrid Mode:");
            Console.WriteLine("   1. Combine ML-KEM-768 for key exchange");
            Console.WriteLine("   2. Use AES-256 for data encryption");
            Console.WriteLine("   3. Apply ML-DSA for signatures");
            Console.WriteLine("   4. Monitor performance (PQC keys are larger)");
            Console.WriteLine("   5. Test thoroughly before production");
        }
        else
        {
            Console.WriteLine("ℹ️  PQC not available - Current setup:");
            Console.WriteLine("   1. Using AES-256-CBC (Classical)");
            Console.WriteLine("   2. Using SHA-256 for hashing");
            Console.WriteLine("   3. Upgrade to .NET 10 for PQC support");
            Console.WriteLine("   4. Plan migration path to hybrid mode");
        }
        
        Console.WriteLine();

        // 5. معلومات إضافية
        Console.WriteLine("📚 PQC Resources:");
        Console.WriteLine("═══════════════════════════════════════════════════");
        Console.WriteLine("   • NIST PQC Standards: csrc.nist.gov/pqc");
        Console.WriteLine("   • .NET 10 Docs: learn.microsoft.com/dotnet/core/whats-new/dotnet-10");
        Console.WriteLine("   • ML-KEM (FIPS 203): Key Encapsulation");
        Console.WriteLine("   • ML-DSA (FIPS 204): Digital Signatures");
        Console.WriteLine("   • SLH-DSA (FIPS 205): Stateless Hash Signatures");
        Console.WriteLine();

        // 6. خارطة الطريق
        Console.WriteLine("🗺️  EntityCrypt PQC Roadmap:");
        Console.WriteLine("═══════════════════════════════════════════════════");
        Console.WriteLine("   Phase 1 (Current): Classical encryption (AES-256) ✅");
        Console.WriteLine("   Phase 2 (Q1 2025): Hybrid mode preparation ⏳");
        Console.WriteLine("   Phase 3 (Q2 2025): ML-KEM integration 🔜");
        Console.WriteLine("   Phase 4 (Q3 2025): ML-DSA signatures 🔜");
        Console.WriteLine("   Phase 5 (Q4 2025): Full PQC migration 🔜");
        Console.WriteLine();

        Console.WriteLine("═══════════════════════════════════════════════════");
        Console.WriteLine("🎉 Demo completed!");
        Console.WriteLine();
    }
}
