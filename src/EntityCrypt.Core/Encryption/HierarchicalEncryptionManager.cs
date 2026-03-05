using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using EntityCrypt.Core.Models;

namespace EntityCrypt.Core.Encryption;

/// <summary>
/// المدير الرئيسي للتشفير الهرمي متعدد الطبقات
/// يعمل كـ "Matryoshka/Genome CRISPR" للبيانات
/// 
/// ميزات:
/// - يعمل في البيئات الخاملة بدون تأثير على الأداء
/// - دعم كامل لـ WASM وLinux وWindows
/// - لا يوجد تبعيات خارجية
/// - تسجيل شفاف لجميع العمليات
/// - thread-safe بالكامل
/// </summary>
public sealed class HierarchicalEncryptionManager : IDisposable
{
    private readonly string _instanceKey;
    private readonly ConcurrentDictionary<string, EncryptionLayer> _layers = new();
    private readonly ConcurrentBag<EncryptionLog> _logs = new();
    private readonly AES256EncryptionProvider _aesProvider;
    private readonly SHA256HashProvider _hashProvider;
    private readonly SecureRandomGenerator _randomGenerator;
    private readonly ExecutionEnvironment _environment;

    private bool _disposed;

    public string InstanceKey => _instanceKey;
    public IReadOnlyList<EncryptionLog> Logs => _logs.ToList();
    public IReadOnlyDictionary<string, EncryptionLayer> Layers => _layers;
    public ExecutionEnvironment Environment => _environment;

    /// <summary>
    /// إنشاء مدير جديد مع مفتاح Instance فريد
    /// </summary>
    public HierarchicalEncryptionManager(string? instanceKey = null)
    {
        // ⚠️ CRITICAL: التحقق من ترميز UTF-8 أولاً لمنع فساد البيانات
        var encodingTest = Utilities.EncodingValidator.ValidateEncoding();
        if (!encodingTest.AllTestsPassed)
        {
            // تحذير بدون إيقاف (للتوافقية)
            Console.WriteLine("⚠️ WARNING: UTF-8 encoding validation failed. Data corruption may occur.");
        }
        
        _environment = ExecutionEnvironment.Detect();
        _randomGenerator = new SecureRandomGenerator();
        _instanceKey = instanceKey ?? _randomGenerator.GenerateInstanceKey();
        _aesProvider = new AES256EncryptionProvider();
        _hashProvider = new SHA256HashProvider();
        
        LogOperation(
            EncryptionOperation.CreateLayer, 
            "System", 
            "HierarchicalEncryptionManager", 
            0,
            TimeSpan.Zero,
            true,
            null
        );
    }

    #region Layer Management

    /// <summary>
    /// إنشاء طبقة تشفير جديدة في التسلسل الهرمي
    /// </summary>
    public EncryptionLayer CreateEncryptionLayer(string tableName, string? previousLayerHash = null)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentException.ThrowIfNullOrWhiteSpace(tableName, nameof(tableName));

        var sw = Stopwatch.StartNew();
        
        try
        {
            // تحديد رقم الطبقة
            var layerIndex = _layers.Count + 1;
            
            // إنشاء البذورت (Seed)
            var timestamp = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds().ToString();
            var seed = previousLayerHash != null 
                ? $"{previousLayerHash}:{timestamp}"
                : $"{_instanceKey}:{timestamp}";

            // حساب Hash الجدول
            var tableHash = _hashProvider.ComputeHash(seed);

            // اسم الجدول المشفر
            var encryptedTableName = layerIndex == 1
                ? $"tbl_{_instanceKey[..8]}_{timestamp}"
                : $"tbl_{tableHash[..16]}";

            // مفتاح تشفير الحقول
            var fieldEncryptionKey = _hashProvider.ComputeHash($"{tableHash}:fields");

            // إنشاء الطبقة
            var layer = new EncryptionLayer
            {
                OriginalTableName = tableName,
                EncryptedTableName = encryptedTableName,
                TableHash = tableHash,
                PreviousLayerHash = previousLayerHash,
                FieldEncryptionKey = fieldEncryptionKey,
                LayerIndex = layerIndex,
                Seed = seed,
                CreatedAt = DateTimeOffset.UtcNow,
                Metadata = new Dictionary<string, object>
                {
                    ["Environment"] = _environment.Platform,
                    ["CreatedInWasm"] = _environment.IsWasm,
                    ["IsDormant"] = _environment.IsDormant
                }
            };

            // حفظ الطبقة (thread-safe)
            if (!_layers.TryAdd(tableName, layer))
            {
                throw new InvalidOperationException($"الطبقة {tableName} موجودة بالفعل");
            }

            sw.Stop();
            LogOperation(EncryptionOperation.CreateLayer, tableName, layer.EncryptedTableName, 0, sw.Elapsed);

            return layer;
        }
        catch (Exception ex)
        {
            sw.Stop();
            LogOperation(EncryptionOperation.CreateLayer, tableName, "Error", 0, sw.Elapsed, false, ex.Message);
            throw;
        }
    }

    /// <summary>
    /// الحصول على طبقة بواسطة اسم الجدول
    /// </summary>
    public EncryptionLayer? GetLayerByTableName(string tableName)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        return _layers.GetValueOrDefault(tableName);
    }

    /// <summary>
    /// إنشاء سلسلة كاملة من الطبقات
    /// </summary>
    public IReadOnlyList<EncryptionLayer> CreateLayerChain(params string[] tableNames)
    {
        if (_disposed)
            throw new ObjectDisposedException(nameof(HierarchicalEncryptionManager));
        
        if (tableNames.Length == 0)
            throw new ArgumentException("يجب توفير اسم جدول واحد على الأقل", nameof(tableNames));

        var layers = new List<EncryptionLayer>();
        string? previousHash = null;

        foreach (var tableName in tableNames)
        {
            var layer = CreateEncryptionLayer(tableName, previousHash);
            layers.Add(layer);
            previousHash = layer.TableHash;
        }

        return layers;
    }

    #endregion

    #region Field Encryption/Decryption

    /// <summary>
    /// تشفير اسم حقل
    /// </summary>
    public string EncryptFieldName(string fieldName, EncryptionLayer layer)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentException.ThrowIfNullOrWhiteSpace(fieldName, nameof(fieldName));
        ArgumentNullException.ThrowIfNull(layer, nameof(layer));

        var fieldHash = _hashProvider.ComputeHash($"{layer.TableHash}:{fieldName}");
        var encryptedName = $"fld_{fieldHash[..12]}";

        // حفظ في الخريطة (thread-safe)
        layer.FieldMapping.TryAdd(fieldName, encryptedName);

        return encryptedName;
    }

    /// <summary>
    /// تشفير قيمة حقل
    /// </summary>
    public string EncryptFieldValue(string value, EncryptionLayer layer)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentNullException.ThrowIfNull(layer, nameof(layer));

        if (string.IsNullOrEmpty(value))
            return string.Empty;

        return _aesProvider.Encrypt(value, layer.FieldEncryptionKey);
    }

    /// <summary>
    /// فك تشفير قيمة حقل
    /// </summary>
    public string DecryptFieldValue(string encryptedValue, EncryptionLayer layer)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentNullException.ThrowIfNull(layer, nameof(layer));

        if (string.IsNullOrEmpty(encryptedValue))
            return string.Empty;

        return _aesProvider.Decrypt(encryptedValue, layer.FieldEncryptionKey);
    }

    #endregion

    #region Row Operations

    /// <summary>
    /// تشفير صف كامل من البيانات
    /// </summary>
    public Dictionary<string, string> EncryptRow(
        Dictionary<string, string> row, 
        EncryptionLayer layer)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentNullException.ThrowIfNull(row, nameof(row));
        ArgumentNullException.ThrowIfNull(layer, nameof(layer));

        var sw = Stopwatch.StartNew();
        
        try
        {
            var encryptedRow = new Dictionary<string, string>(row.Count);

            foreach (var (fieldName, value) in row)
            {
                var encryptedFieldName = EncryptFieldName(fieldName, layer);
                var encryptedValue = EncryptFieldValue(value, layer);
                encryptedRow[encryptedFieldName] = encryptedValue;
            }

            sw.Stop();
            LogOperation(EncryptionOperation.Encrypt, layer.OriginalTableName, 
                         layer.EncryptedTableName, row.Count, sw.Elapsed);

            return encryptedRow;
        }
        catch (Exception ex)
        {
            sw.Stop();
            LogOperation(EncryptionOperation.Encrypt, layer.OriginalTableName, 
                         layer.EncryptedTableName, row.Count, sw.Elapsed, false, ex.Message);
            throw;
        }
    }

    /// <summary>
    /// فك تشفير صف كامل
    /// </summary>
    public Dictionary<string, string> DecryptRow(
        Dictionary<string, string> encryptedRow,
        EncryptionLayer layer)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentNullException.ThrowIfNull(encryptedRow, nameof(encryptedRow));
        ArgumentNullException.ThrowIfNull(layer, nameof(layer));

        var sw = Stopwatch.StartNew();
        
        try
        {
            var decryptedRow = new Dictionary<string, string>(encryptedRow.Count);
            var reverseMapping = layer.FieldMapping.ToDictionary(x => x.Value, x => x.Key);

            foreach (var (encryptedFieldName, encryptedValue) in encryptedRow)
            {
                if (reverseMapping.TryGetValue(encryptedFieldName, out var originalFieldName))
                {
                    var decryptedValue = DecryptFieldValue(encryptedValue, layer);
                    decryptedRow[originalFieldName] = decryptedValue;
                }
            }

            sw.Stop();
            LogOperation(EncryptionOperation.Decrypt, layer.OriginalTableName,
                         layer.EncryptedTableName, encryptedRow.Count, sw.Elapsed);

            return decryptedRow;
        }
        catch (Exception ex)
        {
            sw.Stop();
            LogOperation(EncryptionOperation.Decrypt, layer.OriginalTableName,
                         layer.EncryptedTableName, encryptedRow.Count, sw.Elapsed, false, ex.Message);
            throw;
        }
    }

    #endregion

    #region Manifest Management

    /// <summary>
    /// إنشاء بيان التشفير الكامل
    /// </summary>
    public EncryptionManifest GenerateManifest(string? ownerIdentifier = null, LicenseInfo? license = null)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        var manifest = new EncryptionManifest
        {
            InstanceKey = _instanceKey,
            Version = "1.0.0",
            Layers = _layers.Values.OrderBy(l => l.LayerIndex).ToList(),
            TableMapping = _layers.ToDictionary(x => x.Key, x => x.Value.EncryptedTableName),
            OwnerIdentifier = ownerIdentifier,
            License = license,
            CreatedAt = DateTimeOffset.UtcNow
        };

        // توقيع البيان
        var manifestJson = manifest.ExportToJson(includeSecrets: true);
        var signature = _hashProvider.ComputeHMAC(manifestJson, _instanceKey);

        return manifest with { Signature = signature };
    }

    /// <summary>
    /// التحقق من صحة البيان
    /// </summary>
    public bool VerifyManifest(EncryptionManifest manifest)
    {
        ArgumentNullException.ThrowIfNull(manifest, nameof(manifest));

        if (string.IsNullOrEmpty(manifest.Signature))
            return false;

        var manifestWithoutSignature = manifest with { Signature = null };
        var manifestJson = manifestWithoutSignature.ExportToJson(includeSecrets: true);
        
        return _hashProvider.VerifyHMAC(manifestJson, _instanceKey, manifest.Signature);
    }

    #endregion

    #region Logging

    /// <summary>
    /// تسجيل عملية
    /// </summary>
    private void LogOperation(
        EncryptionOperation operation,
        string layerName,
        string entityType,
        int propertyCount,
        TimeSpan duration,
        bool success = true,
        string? errorMessage = null)
    {
        if (_disposed)
            return;

        var log = new EncryptionLog
        {
            Operation = operation,
            LayerName = layerName,
            EntityType = entityType,
            PropertyCount = propertyCount,
            Duration = duration,
            Success = success,
            ErrorMessage = errorMessage,
            Environment = _environment
        };

        _logs.Add(log);
    }

    /// <summary>
    /// الحصول على إحصائيات الأداء
    /// </summary>
    public PerformanceStatistics GetPerformanceStatistics()
    {
        var logs = _logs.ToList();
        
        return new PerformanceStatistics
        {
            TotalOperations = logs.Count,
            SuccessfulOperations = logs.Count(l => l.Success),
            FailedOperations = logs.Count(l => !l.Success),
            AverageEncryptionTime = logs
                .Where(l => l.Operation == EncryptionOperation.Encrypt)
                .Average(l => l.Duration.TotalMilliseconds),
            AverageDecryptionTime = logs
                .Where(l => l.Operation == EncryptionOperation.Decrypt)
                .Average(l => l.Duration.TotalMilliseconds),
            TotalLayersCreated = _layers.Count,
            Environment = _environment
        };
    }

    /// <summary>
    /// مسح السجلات
    /// </summary>
    public void ClearLogs()
    {
        while (_logs.TryTake(out _)) { }
    }

    #endregion

    #region IDisposable

    public void Dispose()
    {
        if (_disposed)
            return;

        _disposed = true;
        _aesProvider?.Dispose();
        _logs.Clear();
        _layers.Clear();

        GC.SuppressFinalize(this);
    }

    #endregion
}

/// <summary>
/// إحصائيات الأداء
/// </summary>
public sealed record PerformanceStatistics
{
    public int TotalOperations { get; init; }
    public int SuccessfulOperations { get; init; }
    public int FailedOperations { get; init; }
    public double AverageEncryptionTime { get; init; }
    public double AverageDecryptionTime { get; init; }
    public int TotalLayersCreated { get; init; }
    public required ExecutionEnvironment Environment { get; init; }
}
