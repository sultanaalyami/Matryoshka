using System;
using System.Diagnostics;
using System.Text;
using EntityCrypt.Core.Encryption;
using EntityCrypt.Core.Encryption.PostQuantum;

namespace VisualStorage.Demos;

/// <summary>
/// عرض توضيحي سريع للأداء (بدون BenchmarkDotNet)
/// للعرض في القائمة التفاعلية
/// </summary>
class PerformanceDemoQuick
{
    public static void Run()
    {
        Console.Clear();
        Console.OutputEncoding = Encoding.UTF8;
        
        Console.WriteLine("╔════════════════════════════════════════════════════════╗");
        Console.WriteLine("║   EntityCrypt - Performance Benchmarks Quick Demo     ║");
        Console.WriteLine("╚════════════════════════════════════════════════════════╝");
        Console.WriteLine();

        // 1. Classical Encryption
        Console.WriteLine("🔬 Testing Classical Encryption (AES-256)...");
        Console.WriteLine("═══════════════════════════════════════════════════════");
        TestClassicalEncryption();

        Console.WriteLine();

        // 2. Hybrid Encryption
        Console.WriteLine("🔬 Testing Hybrid Encryption (Classical + PQC)...");
        Console.WriteLine("═══════════════════════════════════════════════════════");
        TestHybridEncryption();

        Console.WriteLine();

        // 3. Layer Creation
        Console.WriteLine("🔬 Testing Layer Creation...");
        Console.WriteLine("═══════════════════════════════════════════════════════");
        TestLayerCreation();

        Console.WriteLine();

        // 4. معلومات Benchmarks الكامل
        Console.WriteLine("📊 For Comprehensive Benchmarks:");
        Console.WriteLine("═══════════════════════════════════════════════════════");
        Console.WriteLine("Run the dedicated benchmark project:");
        Console.WriteLine();
        Console.WriteLine("  dotnet run --project samples/EntityCrypt.Benchmarks/EntityCrypt.Benchmarks.csproj -c Release");
        Console.WriteLine();
        Console.WriteLine("This will:");
        Console.WriteLine("  • Use BenchmarkDotNet for accurate measurements");
        Console.WriteLine("  • Test multiple iterations (warmup + actual)");
        Console.WriteLine("  • Measure memory allocations");
        Console.WriteLine("  • Generate detailed reports (Markdown, HTML, CSV)");
        Console.WriteLine("  • Compare Classical vs Hybrid vs PQC");
        Console.WriteLine();
        Console.WriteLine("═══════════════════════════════════════════════════════");
    }

    private static void TestClassicalEncryption()
    {
        using var manager = new HierarchicalEncryptionManager();
        var layer = manager.CreateEncryptionLayer("BenchmarkTest");

        var testData = "مرحباً بك في EntityCrypt - اختبار الأداء 🔐";
        const int iterations = 1000;

        // Encrypt
        var sw = Stopwatch.StartNew();
        for (int i = 0; i < iterations; i++)
        {
            manager.EncryptFieldValue(testData, layer);
        }
        sw.Stop();
        var encryptTime = sw.Elapsed.TotalMilliseconds / iterations;

        // Decrypt
        var encrypted = manager.EncryptFieldValue(testData, layer);
        sw.Restart();
        for (int i = 0; i < iterations; i++)
        {
            manager.DecryptFieldValue(encrypted, layer);
        }
        sw.Stop();
        var decryptTime = sw.Elapsed.TotalMilliseconds / iterations;

        Console.WriteLine($"  Encrypt (avg): {encryptTime:F3} ms");
        Console.WriteLine($"  Decrypt (avg): {decryptTime:F3} ms");
        Console.WriteLine($"  Throughput:    {1000.0 / encryptTime:F0} ops/sec");
        Console.WriteLine($"  Data Size:     {testData.Length} chars → {encrypted.Length} bytes");
    }

    private static void TestHybridEncryption()
    {
        using var hybridProvider = new HybridEncryptionProvider();
        
        var testData = "مرحباً بك في EntityCrypt - اختبار الأداء 🔐";
        const string classicalKey = "benchmark-key";
        const int iterations = 100; // أقل لأن PQC أبطأ

        // Generate Keys
        var sw = Stopwatch.StartNew();
        var keyPair = hybridProvider.GenerateMlKemKeyPair();
        sw.Stop();
        var keyGenTime = sw.Elapsed.TotalMilliseconds;

        if (keyPair.HasValue)
        {
            Console.WriteLine($"  Key Generation:   {keyGenTime:F3} ms");
            Console.WriteLine($"  Public Key Size:  {keyPair.Value.PublicKey.Length} bytes");
            Console.WriteLine($"  Private Key Size: {keyPair.Value.PrivateKey.Length} bytes");

            // Encrypt
            sw.Restart();
            for (int i = 0; i < iterations; i++)
            {
                hybridProvider.EncryptHybrid(testData, classicalKey, keyPair.Value.PublicKey);
            }
            sw.Stop();
            var encryptTime = sw.Elapsed.TotalMilliseconds / iterations;

            // Decrypt
            var encrypted = hybridProvider.EncryptHybrid(testData, classicalKey, keyPair.Value.PublicKey);
            sw.Restart();
            for (int i = 0; i < iterations; i++)
            {
                hybridProvider.DecryptHybrid(encrypted, classicalKey, keyPair.Value.PrivateKey);
            }
            sw.Stop();
            var decryptTime = sw.Elapsed.TotalMilliseconds / iterations;

            Console.WriteLine($"  Encrypt (avg):    {encryptTime:F3} ms");
            Console.WriteLine($"  Decrypt (avg):    {decryptTime:F3} ms");
            Console.WriteLine($"  Throughput:       {1000.0 / encryptTime:F0} ops/sec");
        }
        else
        {
            Console.WriteLine("  ⚠️ PQC not available (simulation mode)");
        }
    }

    private static void TestLayerCreation()
    {
        using var manager = new HierarchicalEncryptionManager();
        
        const int iterations = 100;

        var sw = Stopwatch.StartNew();
        for (int i = 0; i < iterations; i++)
        {
            manager.CreateEncryptionLayer($"Layer_{i}");
        }
        sw.Stop();

        var avgTime = sw.Elapsed.TotalMilliseconds / iterations;
        
        Console.WriteLine($"  Create Layer (avg): {avgTime:F3} ms");
        Console.WriteLine($"  Throughput:         {1000.0 / avgTime:F0} layers/sec");
        Console.WriteLine($"  Total Layers:       {iterations}");
    }
}
