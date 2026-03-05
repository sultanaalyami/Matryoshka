using System;
using System.Text;
using EntityCrypt.Core.Encryption;
using VisualStorage.Models;
using VisualStorage.Demos;

namespace VisualStorage;

/// <summary>
/// برنامج تجريبي لإظهار إمكانيات EntityCrypt
/// مع نظام Visual Storage للمهام
/// </summary>
class Program
{
    static void Main(string[] args)
    {
        // ⚠️ CRITICAL: تفعيل UTF-8 للـ Console لدعم العربية والرموز
        Console.OutputEncoding = Encoding.UTF8;
        Console.InputEncoding = Encoding.UTF8;

        // عرض القائمة
        while (true)
        {
            Console.Clear();
            Console.WriteLine("╔════════════════════════════════════════════════════════╗");
            Console.WriteLine("║          🔐 EntityCrypt Demo Suite                     ║");
            Console.WriteLine("╚════════════════════════════════════════════════════════╝");
            Console.WriteLine();
            Console.WriteLine("Choose a demo:");
            Console.WriteLine();
            Console.WriteLine("  1️⃣  Visual Storage (Hierarchical Encryption)");
            Console.WriteLine("  2️⃣  Post-Quantum Cryptography (PQC) - .NET 10 Ready");
            Console.WriteLine("  3️⃣  Performance Benchmarks");
            Console.WriteLine("  4️⃣  UTF-8 Encoding Validation ⚠️ CRITICAL");
            Console.WriteLine("  0️⃣  Exit");
            Console.WriteLine();
            Console.Write("Enter your choice: ");

            var choice = Console.ReadLine();

            switch (choice)
            {
                case "1":
                    RunVisualStorageDemo();
                    break;
                case "2":
                    PostQuantumDemo.Run();
                    break;
                case "3":
                    PerformanceDemoQuick.Run();
                    break;
                case "4":
                    EncodingValidationDemo.Run();
                    break;
                case "0":
                    Console.WriteLine("\n👋 Goodbye!");
                    return;
                default:
                    Console.WriteLine("\n❌ Invalid choice. Try again.");
                    System.Threading.Thread.Sleep(1500);
                    break;
            }

            if (choice != "0")
            {
                Console.WriteLine("\nPress any key to return to menu...");
                Console.ReadKey();
            }
        }
    }

    static void RunVisualStorageDemo()
    {
        Console.Clear();
        Console.WriteLine("🔐 EntityCrypt - Visual Storage Demo");
        Console.WriteLine("=====================================\n");

        // إنشاء مدير التشفير
        using var encryptionManager = new HierarchicalEncryptionManager();
        
        Console.WriteLine($"✅ Instance Key: {encryptionManager.InstanceKey[..16]}...");
        Console.WriteLine($"🌍 Environment: {encryptionManager.Environment.Platform}");
        Console.WriteLine($"🔧 Is WASM: {encryptionManager.Environment.IsWasm}");
        Console.WriteLine($"💤 Is Dormant: {encryptionManager.Environment.IsDormant}\n");

        // إنشاء السلسلة الهرمية الكاملة (5 طبقات)
        Console.WriteLine("📊 Creating encryption layer chain...");
        var layers = encryptionManager.CreateLayerChain(
            "MainTasks",
            "ParentTasks",
            "SubTasks",
            "TaskViewMeta",
            "DomLayoutInstructions"
        );

        Console.WriteLine($"✅ Created {layers.Count} layers\n");

        // عرض معلومات الطبقات
        for (int i = 0; i < layers.Count; i++)
        {
            var layer = layers[i];
            Console.WriteLine($"Layer {i + 1}: {layer.OriginalTableName}");
            Console.WriteLine($"  Encrypted Name: {layer.EncryptedTableName}");
            Console.WriteLine($"  Hash: {layer.TableHash[..16]}...");
            Console.WriteLine($"  Previous Hash: {layer.PreviousLayerHash?[..16] ?? "null (first layer)"}...");
            Console.WriteLine();
        }

        // مثال: تشفير مهمة رئيسية
        Console.WriteLine("🔒 Encrypting a Main Task...");
        var mainTaskData = new Dictionary<string, string>
        {
            ["MainTaskID"] = Guid.NewGuid().ToString(),
            ["InstanceKey"] = encryptionManager.InstanceKey,
            ["Name"] = "مشروع تطوير نظام إدارة المهام",
            ["CreatedAt"] = DateTime.UtcNow.ToString("O"),
            ["LastModifiedAt"] = DateTime.UtcNow.ToString("O")
        };

        var encryptedMainTask = encryptionManager.EncryptRow(mainTaskData, layers[0]);
        
        Console.WriteLine("✅ Encrypted successfully!");
        Console.WriteLine("\n📝 Original Data:");
        foreach (var (key, value) in mainTaskData)
        {
            Console.WriteLine($"  {key}: {value}");
        }

        Console.WriteLine("\n🔐 Encrypted Data:");
        foreach (var (key, value) in encryptedMainTask)
        {
            Console.WriteLine($"  {key}: {value[..Math.Min(50, value.Length)]}...");
        }

        // فك التشفير
        Console.WriteLine("\n🔓 Decrypting...");
        var decryptedMainTask = encryptionManager.DecryptRow(encryptedMainTask, layers[0]);
        
        Console.WriteLine("✅ Decrypted successfully!");
        Console.WriteLine("\n📝 Decrypted Data:");
        foreach (var (key, value) in decryptedMainTask)
        {
            Console.WriteLine($"  {key}: {value}");
        }

        // التحقق من صحة البيانات
        Console.WriteLine("\n✔️ Verifying data integrity...");
        bool isValid = mainTaskData.All(kvp => 
            decryptedMainTask.ContainsKey(kvp.Key) && 
            decryptedMainTask[kvp.Key] == kvp.Value
        );
        Console.WriteLine(isValid ? "✅ Data integrity verified!" : "❌ Data mismatch!");

        // مثال: تشفير مهمة فرعية
        Console.WriteLine("\n🔒 Encrypting a Parent Task...");
        var parentTaskData = new Dictionary<string, string>
        {
            ["ParentTaskID"] = Guid.NewGuid().ToString(),
            ["MainTaskID"] = mainTaskData["MainTaskID"],
            ["InstanceKey"] = encryptionManager.InstanceKey,
            ["ParentTaskLevel"] = "1",
            ["Name"] = "مرحلة التصميم",
            ["Status"] = "In Progress",
            ["CreatedAt"] = DateTime.UtcNow.ToString("O"),
            ["LastModifiedAt"] = DateTime.UtcNow.ToString("O")
        };

        var encryptedParentTask = encryptionManager.EncryptRow(parentTaskData, layers[1]);
        Console.WriteLine("✅ Parent Task encrypted successfully!");

        // إحصائيات الأداء
        Console.WriteLine("\n📊 Performance Statistics:");
        var stats = encryptionManager.GetPerformanceStatistics();
        Console.WriteLine($"  Total Operations: {stats.TotalOperations}");
        Console.WriteLine($"  Successful: {stats.SuccessfulOperations}");
        Console.WriteLine($"  Failed: {stats.FailedOperations}");
        Console.WriteLine($"  Avg Encryption Time: {stats.AverageEncryptionTime:F3}ms");
        Console.WriteLine($"  Avg Decryption Time: {stats.AverageDecryptionTime:F3}ms");
        Console.WriteLine($"  Total Layers: {stats.TotalLayersCreated}");

        // تصدير البيان
        Console.WriteLine("\n📄 Generating Encryption Manifest...");
        var manifest = encryptionManager.GenerateManifest(
            ownerIdentifier: "Visual Storage Demo",
            license: new EntityCrypt.Core.Models.LicenseInfo
            {
                LicenseType = "Demo",
                LicensedTo = "EntityCrypt Team"
            }
        );

        Console.WriteLine($"  Manifest ID: {manifest.ManifestId}");
        Console.WriteLine($"  Version: {manifest.Version}");
        Console.WriteLine($"  Created At: {manifest.CreatedAt:G}");
        Console.WriteLine($"  Total Layers: {manifest.Layers.Count}");

        // حفظ البيان
        var manifestJson = manifest.ExportToJson(includeSecrets: false);
        File.WriteAllText("visual-storage-manifest.json", manifestJson);
        Console.WriteLine("\n✅ Manifest saved to: visual-storage-manifest.json");

        // عرض السجلات
        Console.WriteLine("\n📋 Encryption Logs (last 5):");
        var recentLogs = encryptionManager.Logs.TakeLast(5);
        foreach (var log in recentLogs)
        {
            var status = log.Success ? "✅" : "❌";
            Console.WriteLine($"  {status} [{log.Timestamp:HH:mm:ss.fff}] {log.Operation}: {log.LayerName} ({log.Duration.TotalMilliseconds:F2}ms)");
        }

        Console.WriteLine("\n🎉 Demo completed successfully!");
    }
}
