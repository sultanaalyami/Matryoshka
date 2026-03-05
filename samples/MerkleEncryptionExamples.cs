using EntityCrypt.EFCore.Context;
using EntityCrypt.EFCore.Security;
using EntityCrypt.EFCore.Attributes; // 🔥 Added for EncryptionLevel
using System.Text;

namespace Matryoshka.Examples;

/// <summary>
/// مثال عملي على استخدام Merkle Tree مع Adaptive Encryption
/// </summary>
public static class MerkleEncryptionExample
{
    /// <summary>
    /// مثال كامل: إعداد وتشغيل نظام التشفير
    /// </summary>
    public static void RunCompleteExample()
    {
        Console.WriteLine("╔══════════════════════════════════════════════════════════════╗");
        Console.WriteLine("║  Merkle Tree + Adaptive Encryption - مثال عملي             ║");
        Console.WriteLine("╚══════════════════════════════════════════════════════════════╝");
        Console.WriteLine();

        // 1️⃣ الإعداد
        Console.WriteLine("1️⃣ إعداد خدمة التشفير...");
        var service = SetupEncryptionService();
        Console.WriteLine("   ✅ تم الإعداد بنجاح\n");

        // 2️⃣ تسجيل قاعدة البيانات
        Console.WriteLine("2️⃣ تسجيل قاعدة البيانات في Merkle Tree...");
        var dbKey = RegisterDatabase(service);
        Console.WriteLine($"   ✅ Database Key: {Convert.ToBase64String(dbKey.Key)[..32]}...");
        Console.WriteLine($"   ✅ Root Hash: {Convert.ToBase64String(dbKey.RootHash)[..32]}...");
        Console.WriteLine($"   ✅ Proof Depth: {dbKey.MerkleProof.Path.Count}");
        Console.WriteLine($"   ✅ Security Level: {service.LastConsensusCheck?.SecurityLevel}-bit\n");

        // 3️⃣ التشفير
        Console.WriteLine("3️⃣ تشفير بيانات المستخدم...");
        var userData = new Dictionary<string, object>
        {
            ["UserName"] = "admin",
            ["Email"] = "admin@example.com",
            ["PhoneNumber"] = "+966501234567",
            ["CreatedAt"] = DateTime.UtcNow
        };

        var encrypted = EncryptUserData(service, userData);
        Console.WriteLine($"   ✅ تم تشفير {encrypted.Count} حقل بنجاح\n");

        // 4️⃣ فك التشفير
        Console.WriteLine("4️⃣ فك تشفير البيانات...");
        var decrypted = DecryptUserData(service, encrypted);
        Console.WriteLine($"   ✅ تم فك تشفير {decrypted.Count} حقل بنجاح\n");

        // 5️⃣ التحقق من السلامة
        Console.WriteLine("5️⃣ التحقق من سلامة البيانات...");
        VerifyDataIntegrity(userData, decrypted);
        Console.WriteLine("   ✅ جميع البيانات سليمة ومتطابقة\n");

        // 6️⃣ إحصائيات
        Console.WriteLine("6️⃣ الإحصائيات النهائية:");
        PrintStatistics(service);

        Console.WriteLine("\n╔══════════════════════════════════════════════════════════════╗");
        Console.WriteLine("║  ✅ اكتمل المثال بنجاح!                                     ║");
        Console.WriteLine("╚══════════════════════════════════════════════════════════════╝");

        service.Dispose();
    }

    #region Setup

    private static AdaptiveEncryptionService SetupEncryptionService()
    {
        var options = new AdaptiveEncryptionOptions
        {
            // إعدادات التشفير الأساسية
            DefaultLevel = EncryptionLevel.Classical,
            DateTimeEncryption = EncryptionLevel.Classical,
            NumericEncryption = EncryptionLevel.Classical,
            
            // إعدادات PQC
            EnablePqc = true,
            
            // إعدادات Merkle Tree
            EnableMerkleConsensus = true,
            VbeParameters = VbeParameters.Kyber768, // 192-bit security
            RequireConsensusForOperations = true,
            
            // إعدادات الأمان
            TamperThreshold = 3,
            EnableRecoveryMode = true,
            MaxAuditLogs = 10000
        };

        return new AdaptiveEncryptionService(options);
    }

    private static DatabaseKeyInfo RegisterDatabase(AdaptiveEncryptionService service)
    {
        var metadata = Encoding.UTF8.GetBytes(
            $"Database: WasmMvcRuntime | " +
            $"Environment: Production | " +
            $"Created: {DateTime.UtcNow:yyyy-MM-dd}"
        );

        return service.RegisterDatabase("wasmapp-db", metadata);
    }

    #endregion

    #region Encryption/Decryption

    private static Dictionary<string, string> EncryptUserData(
        AdaptiveEncryptionService service,
        Dictionary<string, object> userData)
    {
        var encrypted = new Dictionary<string, string>();

        foreach (var (key, value) in userData)
        {
            var result = service.EncryptSmart(
                value,
                typeof(User),
                key,
                value.GetType()
            );

            if (result.Success)
            {
                encrypted[key] = result.EncryptedValue!;
                Console.WriteLine($"   ✓ {key}: {result.Level}");
            }
            else
            {
                Console.WriteLine($"   ✗ {key}: {result.Error}");
            }
        }

        return encrypted;
    }

    private static Dictionary<string, object> DecryptUserData(
        AdaptiveEncryptionService service,
        Dictionary<string, string> encryptedData)
    {
        var decrypted = new Dictionary<string, object>();

        foreach (var (key, encryptedValue) in encryptedData)
        {
            var propertyType = key switch
            {
                "UserName" => typeof(string),
                "Email" => typeof(string),
                "PhoneNumber" => typeof(string),
                "CreatedAt" => typeof(DateTime),
                _ => typeof(string)
            };

            var result = service.DecryptSmart(
                encryptedValue,
                typeof(User),
                key,
                propertyType
            );

            if (result.Success)
            {
                decrypted[key] = result.Value!;
                Console.WriteLine($"   ✓ {key}: Integrity={result.IntegrityValid}");
            }
            else
            {
                Console.WriteLine($"   ✗ {key}: {result.Error}");
            }
        }

        return decrypted;
    }

    #endregion

    #region Verification

    private static void VerifyDataIntegrity(
        Dictionary<string, object> original,
        Dictionary<string, object> decrypted)
    {
        foreach (var key in original.Keys)
        {
            if (!decrypted.ContainsKey(key))
            {
                Console.WriteLine($"   ✗ {key}: مفقود بعد فك التشفير");
                continue;
            }

            var originalValue = original[key].ToString();
            var decryptedValue = decrypted[key].ToString();

            if (originalValue == decryptedValue)
            {
                Console.WriteLine($"   ✓ {key}: متطابق");
            }
            else
            {
                Console.WriteLine($"   ✗ {key}: غير متطابق");
            }
        }
    }

    private static void PrintStatistics(AdaptiveEncryptionService service)
    {
        var consensus = service.LastConsensusCheck;
        var tampers = service.GetTamperAttempts();
        var logs = service.GetAuditLogs();

        Console.WriteLine($"   • Consensus Status: {(consensus?.IsValid == true ? "✅ Valid" : "❌ Invalid")}");
        Console.WriteLine($"   • Security Level: {consensus?.SecurityLevel}-bit");
        Console.WriteLine($"   • Databases: {consensus?.DatabaseCount}");
        Console.WriteLine($"   • Tamper Attempts: {tampers.Count}");
        Console.WriteLine($"   • Audit Logs: {logs.Count}");
        
        var successfulOps = logs.Count(l => l.Success);
        var failedOps = logs.Count - successfulOps;
        Console.WriteLine($"   • Successful Operations: {successfulOps}");
        Console.WriteLine($"   • Failed Operations: {failedOps}");
    }

    #endregion

    // Test model
    private class User
    {
        public string UserName { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public string PhoneNumber { get; set; } = string.Empty;
        public DateTime CreatedAt { get; set; }
    }
}

/// <summary>
/// مثال متقدم: محاكاة كشف التلاعب
/// </summary>
public static class TamperDetectionExample
{
    public static void RunTamperDetectionDemo()
    {
        Console.WriteLine("╔══════════════════════════════════════════════════════════════╗");
        Console.WriteLine("║  Tamper Detection Demo - محاكاة كشف التلاعب                ║");
        Console.WriteLine("╚══════════════════════════════════════════════════════════════╝");
        Console.WriteLine();

        var options = new AdaptiveEncryptionOptions
        {
            EnableMerkleConsensus = true,
            VbeParameters = VbeParameters.Kyber512,
            TamperThreshold = 2,
            RequireConsensusForOperations = true
        };

        using var service = new AdaptiveEncryptionService(options);
        service.RegisterDatabase("test-db");

        // الاشتراك في حدث التلاعب
        service.TamperDetected += (sender, e) =>
        {
            Console.WriteLine($"\n⚠️  SECURITY ALERT: Tamper Detected!");
            Console.WriteLine($"   Entity: {e.EntityType.Name}");
            Console.WriteLine($"   Property: {e.PropertyName}");
            Console.WriteLine($"   Attempts: {e.AttemptCount}");
            Console.WriteLine($"   Time: {e.Timestamp:yyyy-MM-dd HH:mm:ss}");
        };

        service.EncryptionLevelChanged += (sender, e) =>
        {
            Console.WriteLine($"\n🔐 SECURITY UPGRADE: Encryption Level Changed!");
            Console.WriteLine($"   Key: {e.Key}");
            Console.WriteLine($"   Old Level: {e.OldLevel}");
            Console.WriteLine($"   New Level: {e.NewLevel}");
            Console.WriteLine($"   Reason: {e.Reason}");
        };

        // تشفير عادي
        Console.WriteLine("1️⃣ تشفير البيانات الأصلية...");
        var encrypted = service.EncryptSmart("admin", typeof(User), "UserName", typeof(string));
        Console.WriteLine($"   ✅ Encrypted: {encrypted.EncryptedValue![..50]}...\n");

        // محاكاة بيانات مُتلاعب بها
        Console.WriteLine("2️⃣ محاولة فك تشفير بيانات مُعدّلة...");
        var tamperedData = "tampered:" + encrypted.EncryptedValue;

        for (int i = 1; i <= 3; i++)
        {
            Console.WriteLine($"\n   محاولة #{i}:");
            var result = service.DecryptSmart(tamperedData, typeof(User), "UserName", typeof(string));
            Console.WriteLine($"   Success: {result.Success}");
            Console.WriteLine($"   Integrity: {result.IntegrityValid}");
        }

        Console.WriteLine("\n3️⃣ الإحصائيات النهائية:");
        var tampers = service.GetTamperAttempts();
        Console.WriteLine($"   Total Tamper Attempts: {tampers.Values.Sum()}");
        
        var levels = service.GetAdaptedLevels();
        Console.WriteLine($"   Escalated Levels: {levels.Count}");

        Console.WriteLine("\n✅ Demo completed!");
    }

    private class User
    {
        public string UserName { get; set; } = string.Empty;
    }
}

/// <summary>
/// مثال الأداء: قياس سرعة التشفير
/// </summary>
public static class PerformanceBenchmark
{
    public static void RunPerformanceBenchmark()
    {
        Console.WriteLine("╔══════════════════════════════════════════════════════════════╗");
        Console.WriteLine("║  Performance Benchmark - قياس الأداء                        ║");
        Console.WriteLine("╚══════════════════════════════════════════════════════════════╝");
        Console.WriteLine();

        var iterations = 1000;

        // Test 1: بدون Merkle
        Console.WriteLine($"1️⃣ بدون Merkle Consensus ({iterations} iterations):");
        var withoutMerkle = BenchmarkWithoutMerkle(iterations);
        Console.WriteLine($"   Total: {withoutMerkle.TotalMilliseconds:F2}ms");
        Console.WriteLine($"   Average: {withoutMerkle.TotalMilliseconds / iterations:F3}ms per operation\n");

        // Test 2: مع Merkle (بدون consensus check)
        Console.WriteLine($"2️⃣ مع Merkle (بدون consensus check):");
        var withMerkleNoCheck = BenchmarkWithMerkle(iterations, requireConsensus: false);
        Console.WriteLine($"   Total: {withMerkleNoCheck.TotalMilliseconds:F2}ms");
        Console.WriteLine($"   Average: {withMerkleNoCheck.TotalMilliseconds / iterations:F3}ms per operation");
        Console.WriteLine($"   Overhead: {((withMerkleNoCheck / withoutMerkle - 1) * 100):F1}%\n");

        // Test 3: مع Merkle (مع consensus check)
        Console.WriteLine($"3️⃣ مع Merkle (مع consensus check):");
        var withMerkleAndCheck = BenchmarkWithMerkle(iterations, requireConsensus: true);
        Console.WriteLine($"   Total: {withMerkleAndCheck.TotalMilliseconds:F2}ms");
        Console.WriteLine($"   Average: {withMerkleAndCheck.TotalMilliseconds / iterations:F3}ms per operation");
        Console.WriteLine($"   Overhead: {((withMerkleAndCheck / withoutMerkle - 1) * 100):F1}%\n");

        Console.WriteLine("✅ Benchmark completed!");
    }

    private static TimeSpan BenchmarkWithoutMerkle(int iterations)
    {
        var options = new AdaptiveEncryptionOptions
        {
            EnableMerkleConsensus = false
        };

        using var service = new AdaptiveEncryptionService(options);

        var sw = System.Diagnostics.Stopwatch.StartNew();

        for (int i = 0; i < iterations; i++)
        {
            service.EncryptSmart($"test-{i}", typeof(User), "UserName", typeof(string));
        }

        sw.Stop();
        return sw.Elapsed;
    }

    private static TimeSpan BenchmarkWithMerkle(int iterations, bool requireConsensus)
    {
        var options = new AdaptiveEncryptionOptions
        {
            EnableMerkleConsensus = true,
            VbeParameters = VbeParameters.Kyber512,
            RequireConsensusForOperations = requireConsensus
        };

        using var service = new AdaptiveEncryptionService(options);
        service.RegisterDatabase("perf-test-db");

        var sw = System.Diagnostics.Stopwatch.StartNew();

        for (int i = 0; i < iterations; i++)
        {
            service.EncryptSmart($"test-{i}", typeof(User), "UserName", typeof(string));
        }

        sw.Stop();
        return sw.Elapsed;
    }

    private class User
    {
        public string UserName { get; set; } = string.Empty;
    }
}
