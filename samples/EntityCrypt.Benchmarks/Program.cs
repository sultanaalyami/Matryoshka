using System;
using System.Text;
using BenchmarkDotNet.Running;

namespace EntityCrypt.Benchmarks;

class Program
{
    static void Main(string[] args)
    {
        Console.OutputEncoding = Encoding.UTF8;
        Console.InputEncoding = Encoding.UTF8;

        Console.WriteLine("╔════════════════════════════════════════════════════════╗");
        Console.WriteLine("║     EntityCrypt Performance Benchmarks - .NET 10       ║");
        Console.WriteLine("╚════════════════════════════════════════════════════════╝");
        Console.WriteLine();
        Console.WriteLine("🔬 Running comprehensive performance tests...");
        Console.WriteLine();
        Console.WriteLine("This will measure:");
        Console.WriteLine("  • Classical Encryption (AES-256)");
        Console.WriteLine("  • Hybrid Encryption (Classical + PQC)");
        Console.WriteLine("  • ML-KEM Key Generation");
        Console.WriteLine("  • Memory Usage");
        Console.WriteLine("  • Throughput");
        Console.WriteLine();
        Console.WriteLine("⏳ Please wait, this may take 5-10 minutes...");
        Console.WriteLine();

        // تشغيل جميع الـ Benchmarks
        var summary = BenchmarkRunner.Run<EncryptionBenchmarks>();

        Console.WriteLine();
        Console.WriteLine("✅ Benchmarks completed!");
        Console.WriteLine($"📊 Results saved to: {summary.ResultsDirectoryPath}");
        Console.WriteLine();
        Console.WriteLine("Press any key to exit...");
        Console.ReadKey();
    }
}
