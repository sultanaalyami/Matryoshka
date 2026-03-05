using BenchmarkDotNet.Attributes;
using BenchmarkDotNet.Running;
using EntityCrypt.Core.Encryption;
using EntityCrypt.Core.Encryption.PostQuantum;
using EntityCrypt.Core.Models;
using System.Text;

namespace EntityCrypt.Benchmarks;

/// <summary>
/// Benchmarks رسمية لـ EntityCrypt - تستخدم ML-KEM الحقيقي
/// قابلة للمراجعة من قبل Red Hat والمجتمع التقني
/// </summary>
[MemoryDiagnoser]
[SimpleJob(warmupCount: 3, iterationCount: 10)]
[MarkdownExporter]
[HtmlExporter]
[CsvExporter]
public class EncryptionBenchmarks
{
    private HierarchicalEncryptionManager _manager = null!;
    private HybridEncryptionProvider _hybridProvider = null!;
    private EncryptionLayer _layer = null!;
    
    private const string TestData = "مرحباً بك في EntityCrypt - اختبار الأداء 🔐";
    private const string ClassicalKey = "benchmark-key-2025";
    
    private Dictionary<string, string> _testRow = null!;
    private byte[] _pqcPublicKey = null!;
    private byte[] _pqcPrivateKey = null!;
    private byte[] _pqcCiphertext = null!;
    private byte[] _sharedSecret = null!;

    [GlobalSetup]
    public void Setup()
    {
        Console.OutputEncoding = Encoding.UTF8;
        
        _manager = new HierarchicalEncryptionManager();
        _layer = _manager.CreateEncryptionLayer("BenchmarkTable");
        
        _hybridProvider = new HybridEncryptionProvider();
        
        // توليد مفاتيح PQC حقيقية
        var keyPair = _hybridProvider.GenerateMlKemKeyPair();
        if (keyPair.HasValue)
        {
            _pqcPublicKey = keyPair.Value.PublicKey;
            _pqcPrivateKey = keyPair.Value.PrivateKey;
            
            // Encapsulate مرة واحدة للإعداد
            var encapResult = _hybridProvider.Encapsulate(_pqcPublicKey);
            if (encapResult.HasValue)
            {
                _pqcCiphertext = encapResult.Value.Ciphertext;
                _sharedSecret = encapResult.Value.SharedSecret;
            }
        }
        else
        {
            // Fallback لمفاتيح وهمية إذا PQC غير متاح
            _pqcPublicKey = new byte[1184];
            _pqcPrivateKey = new byte[2400];
            _pqcCiphertext = new byte[1088];
            _sharedSecret = new byte[32];
        }
        
        _testRow = new Dictionary<string, string>
        {
            ["ID"] = Guid.NewGuid().ToString(),
            ["Name"] = "اختبار الأداء",
            ["Email"] = "test@entitycrypt.io",
            ["Phone"] = "+966501234567",
            ["Address"] = "الرياض، المملكة العربية السعودية"
        };
    }

    [GlobalCleanup]
    public void Cleanup()
    {
        _manager?.Dispose();
        _hybridProvider?.Dispose();
    }

    #region Classical Encryption Benchmarks

    [Benchmark(Baseline = true, Description = "Classical: Encrypt Field (AES-256)")]
    public string Classical_EncryptField()
    {
        return _manager.EncryptFieldValue(TestData, _layer);
    }

    [Benchmark(Description = "Classical: Decrypt Field (AES-256)")]
    public string Classical_DecryptField()
    {
        var encrypted = _manager.EncryptFieldValue(TestData, _layer);
        return _manager.DecryptFieldValue(encrypted, _layer);
    }

    [Benchmark(Description = "Classical: Encrypt Row (5 fields)")]
    public Dictionary<string, string> Classical_EncryptRow()
    {
        return _manager.EncryptRow(_testRow, _layer);
    }

    [Benchmark(Description = "Classical: Decrypt Row (5 fields)")]
    public Dictionary<string, string> Classical_DecryptRow()
    {
        var encrypted = _manager.EncryptRow(_testRow, _layer);
        return _manager.DecryptRow(encrypted, _layer);
    }

    #endregion

    #region PQC Real Benchmarks (ML-KEM-768)

    [Benchmark(Description = "PQC: Generate ML-KEM-768 Key Pair")]
    public (byte[] PublicKey, byte[] PrivateKey)? PQC_GenerateKeyPair()
    {
        return _hybridProvider.GenerateMlKemKeyPair();
    }

    [Benchmark(Description = "PQC: Encapsulate (ML-KEM-768)")]
    public (byte[] Ciphertext, byte[] SharedSecret)? PQC_Encapsulate()
    {
        return _hybridProvider.Encapsulate(_pqcPublicKey);
    }

    [Benchmark(Description = "PQC: Decapsulate (ML-KEM-768)")]
    public byte[]? PQC_Decapsulate()
    {
        return _hybridProvider.Decapsulate(_pqcCiphertext, _pqcPrivateKey);
    }

    #endregion

    #region Hybrid (Classical + PQC) Benchmarks

    [Benchmark(Description = "Hybrid: Encrypt (AES-256 + ML-KEM)")]
    public string Hybrid_Encrypt()
    {
        return _hybridProvider.EncryptHybrid(TestData, ClassicalKey, _pqcPublicKey);
    }

    [Benchmark(Description = "Hybrid: Decrypt (AES-256 + ML-KEM)")]
    public string Hybrid_Decrypt()
    {
        var encrypted = _hybridProvider.EncryptHybrid(TestData, ClassicalKey, _pqcPublicKey);
        return _hybridProvider.DecryptHybrid(encrypted, ClassicalKey, _pqcPrivateKey);
    }

    #endregion

    #region Memory & Throughput

    [Benchmark(Description = "Throughput: Encrypt 100 Fields")]
    public void Throughput_Encrypt100Fields()
    {
        for (int i = 0; i < 100; i++)
        {
            _manager.EncryptFieldValue($"Field_{i}", _layer);
        }
    }

    [Benchmark(Description = "Throughput: Encrypt 10 Rows")]
    public void Throughput_Encrypt10Rows()
    {
        for (int i = 0; i < 10; i++)
        {
            _manager.EncryptRow(_testRow, _layer);
        }
    }

    #endregion
}

/// <summary>
/// Benchmarks لقياس الأحجام الفعلية
/// </summary>
[MemoryDiagnoser]
public class SizeBenchmarks
{
    [Benchmark(Description = "Size: ML-KEM-768 Public Key")]
    public int Size_PqcPublicKey()
    {
        using var provider = new HybridEncryptionProvider();
        var keyPair = provider.GenerateMlKemKeyPair();
        return keyPair?.PublicKey.Length ?? 0;
    }

    [Benchmark(Description = "Size: ML-KEM-768 Private Key")]
    public int Size_PqcPrivateKey()
    {
        using var provider = new HybridEncryptionProvider();
        var keyPair = provider.GenerateMlKemKeyPair();
        return keyPair?.PrivateKey.Length ?? 0;
    }

    [Benchmark(Description = "Size: ML-KEM-768 Ciphertext")]
    public int Size_PqcCiphertext()
    {
        using var provider = new HybridEncryptionProvider();
        var keyPair = provider.GenerateMlKemKeyPair();
        if (keyPair.HasValue)
        {
            var result = provider.Encapsulate(keyPair.Value.PublicKey);
            return result?.Ciphertext.Length ?? 0;
        }
        return 0;
    }
}
