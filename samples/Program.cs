using Matryoshka.Examples;

namespace Matryoshka.Samples;

/// <summary>
/// برنامج تشغيل الأمثلة - Merkle Tree Examples Runner
/// </summary>
public class Program
{
    public static void Main(string[] args)
    {
        Console.WriteLine("╔══════════════════════════════════════════════════════════════╗");
        Console.WriteLine("║  Merkle Tree + Adaptive Encryption - دليل التشغيل          ║");
        Console.WriteLine("╚══════════════════════════════════════════════════════════════╝");
        Console.WriteLine();

        if (args.Length == 0)
        {
            ShowMenu();
            return;
        }

        var choice = args[0].ToLower();
        RunExample(choice);
    }

    private static void ShowMenu()
    {
        Console.WriteLine("اختر مثالاً للتشغيل:");
        Console.WriteLine();
        Console.WriteLine("1️⃣  Complete Example          - مثال شامل كامل");
        Console.WriteLine("2️⃣  Tamper Detection Demo    - عرض كشف التلاعب");
        Console.WriteLine("3️⃣  Performance Benchmark    - قياس الأداء");
        Console.WriteLine("4️⃣  All Examples             - تشغيل جميع الأمثلة");
        Console.WriteLine();
        Console.WriteLine("الاستخدام:");
        Console.WriteLine("  dotnet run --project Matryoshka.csproj -- <number>");
        Console.WriteLine();
        Console.WriteLine("أمثلة:");
        Console.WriteLine("  dotnet run --project Matryoshka.csproj -- 1");
        Console.WriteLine("  dotnet run --project Matryoshka.csproj -- complete");
        Console.WriteLine("  dotnet run --project Matryoshka.csproj -- tamper");
        Console.WriteLine("  dotnet run --project Matryoshka.csproj -- perf");
        Console.WriteLine("  dotnet run --project Matryoshka.csproj -- all");
    }

    private static void RunExample(string choice)
    {
        try
        {
            switch (choice)
            {
                case "1":
                case "complete":
                    MerkleEncryptionExample.RunCompleteExample();
                    break;

                case "2":
                case "tamper":
                    TamperDetectionExample.RunTamperDetectionDemo();
                    break;

                case "3":
                case "perf":
                case "benchmark":
                    PerformanceBenchmark.RunPerformanceBenchmark();
                    break;

                case "4":
                case "all":
                    Console.WriteLine("═══════════════════════════════════════════════════════════");
                    Console.WriteLine("تشغيل جميع الأمثلة...");
                    Console.WriteLine("═══════════════════════════════════════════════════════════");
                    Console.WriteLine();

                    MerkleEncryptionExample.RunCompleteExample();
                    Console.WriteLine("\n" + new string('═', 60) + "\n");

                    TamperDetectionExample.RunTamperDetectionDemo();
                    Console.WriteLine("\n" + new string('═', 60) + "\n");

                    PerformanceBenchmark.RunPerformanceBenchmark();
                    break;

                default:
                    Console.WriteLine($"❌ خيار غير صحيح: {choice}");
                    Console.WriteLine();
                    ShowMenu();
                    break;
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine();
            Console.WriteLine("╔══════════════════════════════════════════════════════════════╗");
            Console.WriteLine("║  ❌ خطأ في التشغيل                                          ║");
            Console.WriteLine("╚══════════════════════════════════════════════════════════════╝");
            Console.WriteLine();
            Console.WriteLine($"الرسالة: {ex.Message}");
            Console.WriteLine();
            Console.WriteLine("Stack Trace:");
            Console.WriteLine(ex.StackTrace);
            Console.WriteLine();
            Console.WriteLine("💡 نصيحة: تأكد من:");
            Console.WriteLine("   1. بناء المشروع بنجاح (dotnet build)");
            Console.WriteLine("   2. وجود جميع المكتبات المطلوبة");
            Console.WriteLine("   3. صحة الإعدادات في appsettings.json");
        }
    }
}
