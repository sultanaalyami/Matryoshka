using System.Collections.Concurrent;
using System.Security.Cryptography;
using EntityCrypt.Core.Encryption;
using EntityCrypt.Core.Encryption.PostQuantum;
using EntityCrypt.EFCore.Attributes;
using EntityCrypt.EFCore.Security; // 🔥 جديد

namespace EntityCrypt.EFCore.Context;

/// <summary>
/// نظام تشفير ذكي متكيف مع Merkle Tree Consensus
/// - يشفر جميع الأنواع بما فيها التواريخ بكفاءة
/// - يوثق الأخطاء تلقائياً
/// - يرفع مستوى التشفير عند اكتشاف التلاعب
/// - يستخدم Merkle Tree للتحقق من سلامة المفاتيح
/// - مبني على معاملات Vᵝε (Kyber PQC)
/// </summary>
public sealed class AdaptiveEncryptionService : IDisposable
{
    #region الحقول والإعدادات

    private readonly AdaptiveEncryptionOptions _options;
    private HierarchicalEncryptionManager _manager = null!;
    private readonly HybridEncryptionProvider? _hybridProvider;
    
    // 🔥 جديد: Merkle Tree للتحقق من المفاتيح
    private readonly MerkleKeyTree? _merkleTree;
    private DatabaseKeyInfo? _currentDatabaseKey;
    
    // كاش للأداء العالي
    private readonly ConcurrentDictionary<Type, EntityEncryptionMetadata> _metadataCache = new();
    private readonly ConcurrentDictionary<string, EncryptionLevel> _adaptedLevels = new();
    private readonly ConcurrentDictionary<string, byte[]> _integrityHashes = new();
    
    // سجل الأخطاء والتكيف
    private readonly ConcurrentQueue<EncryptionAuditLog> _auditLogs = new();
    private readonly ConcurrentDictionary<string, int> _tamperAttempts = new();
    
    // قفل للعمليات الحرجة
    private readonly SemaphoreSlim _adaptLock = new(1, 1);
    
    public event EventHandler<TamperDetectedEventArgs>? TamperDetected;
    public event EventHandler<EncryptionLevelChangedEventArgs>? EncryptionLevelChanged;

    // 🔥 جديد: خصائص Merkle Tree
    public bool UseMerkleConsensus => _merkleTree != null;
    public ConsensusResult? LastConsensusCheck { get; private set; }

    #endregion

    #region المُنشئ

    public AdaptiveEncryptionService(AdaptiveEncryptionOptions options)
    {
        _options = options;
        
        // 🔥 جديد: تهيئة Merkle Tree إذا كان مُفعّلاً
        if (_options.EnableMerkleConsensus)
        {
            var vbeParams = _options.VbeParameters ?? VbeParameters.Kyber512;
            _merkleTree = new MerkleKeyTree(vbeParams);
            
            Console.WriteLine($"🌳 [EntityCrypt] Merkle Tree enabled with {vbeParams}");
        }
        
        // ⚠️ لا ننشئ _manager هنا - سننشئه عند أول استخدام (lazy)
        
        // ⚠️ تعطيل PQC في WebAssembly - ML-KEM غير مدعوم في المتصفح
        if (_options.EnablePqc)
        {
            try
            {
                if (!IsRunningInWebAssembly())
                {
                    _hybridProvider = new HybridEncryptionProvider();
                }
                else
                {
                    Console.WriteLine("⚠️ [EntityCrypt] PQC disabled in WebAssembly environment");
                }
            }
            catch (PlatformNotSupportedException)
            {
                Console.WriteLine("⚠️ [EntityCrypt] PQC not supported on this platform");
            }
        }
    }
    
    /// <summary>
    /// Lazy initialization للـ manager - مع معالجة أخطاء WASM
    /// </summary>
    private HierarchicalEncryptionManager Manager
    {
        get
        {
            if (_manager == null)
            {
                try
                {
                    _manager = new HierarchicalEncryptionManager();
                }
                catch (PlatformNotSupportedException ex)
                {
                    // ⚠️ الخطأ من Environment.UserInteractive في ExecutionEnvironment.Detect()
                    Console.WriteLine($"⚠️ [EntityCrypt] PlatformNotSupportedException in HierarchicalEncryptionManager: {ex.Message}");
                    Console.WriteLine("⚠️ [EntityCrypt] هذا الخطأ شائع في بيئات WebAssembly. تأكد من عدم استخدام واجهات مستخدم تفاعلية.");
                    throw new InvalidOperationException(
                        "EntityCrypt.Core يتطلب بيئة متوافقة مع WASM. " +
                        "يرجى تحديث EntityCrypt.Core لتفادي استخدام Environment.UserInteractive في WebAssembly.", 
                        ex);
                }
            }
            return _manager;
        }
    }
    
    /// <summary>
    /// التحقق من البيئة
    /// </summary>
    private static bool IsRunningInWebAssembly()
    {
        try
        {
            return OperatingSystem.IsBrowser();
        }
        catch
        {
            return false;
        }
    }

    #endregion

    #region 🔥 Merkle Consensus Integration

    /// <summary>
    /// تسجيل قاعدة البيانات في Merkle Tree
    /// </summary>
    public DatabaseKeyInfo RegisterDatabase(string databaseId, byte[]? metadata = null)
    {
        if (_merkleTree == null)
        {
            throw new InvalidOperationException(
                "Merkle Tree not enabled. Set EnableMerkleConsensus = true in options.");
        }

        var keyInfo = _merkleTree.RegisterDatabase(databaseId, metadata);
        _currentDatabaseKey = keyInfo;
        
        // التحقق من الإجماع
        var consensus = _merkleTree.VerifyConsensus();
        LastConsensusCheck = consensus;
        
        if (!consensus.IsValid)
        {
            throw new InvalidOperationException(
                $"Merkle Consensus failed: {consensus.Message}");
        }
        
        Console.WriteLine($"✅ [EntityCrypt] Database registered with consensus verification");
        Console.WriteLine($"   Security Level: {consensus.SecurityLevel}-bit");
        
        return keyInfo;
    }

    /// <summary>
    /// التحقق من الإجماع قبل عملية التشفير
    /// </summary>
    private void VerifyConsensusBeforeOperation()
    {
        if (_merkleTree == null || !_options.RequireConsensusForOperations)
            return;

        var consensus = _merkleTree.VerifyConsensus();
        LastConsensusCheck = consensus;
        
        if (!consensus.IsValid)
        {
            LogAudit(AuditAction.ConsensusFailure, null, "System", 
                EncryptionLevel.Classical, success: false, error: consensus.Message);
            
            throw new InvalidOperationException(
                $"Consensus verification failed: {consensus.Message}");
        }
    }

    #endregion

    #region التشفير الذكي (محدّث)

    /// <summary>
    /// تشفير قيمة بذكاء مع التكيف التلقائي + Merkle Verification
    /// </summary>
    public EncryptionResult EncryptSmart(object? value, Type entityType, string propertyName, Type propertyType)
    {
        if (value == null)
            return EncryptionResult.Null();

        // 🔥 التحقق من الإجماع قبل التشفير
        VerifyConsensusBeforeOperation();

        var key = GetPropertyKey(entityType, propertyName);
        var level = GetAdaptiveLevel(key, propertyType);
        
        try
        {
            // تحويل القيمة لنص
            var stringValue = SmartSerialize(value, propertyType);
            
            // حساب hash للتحقق من السلامة
            var integrityHash = ComputeIntegrityHash(stringValue);
            
            // التشفير حسب المستوى
            var encrypted = level switch
            {
                EncryptionLevel.None => stringValue,
                EncryptionLevel.Classical => EncryptClassical(stringValue, key),
                EncryptionLevel.Hybrid => EncryptHybrid(stringValue, key),
                EncryptionLevel.PostQuantum => EncryptPostQuantum(stringValue, key),
                _ => EncryptClassical(stringValue, key)
            };
            
            // إضافة metadata للتحقق
            var result = WrapWithMetadata(encrypted, level, integrityHash);
            
            // تسجيل العملية
            LogAudit(AuditAction.Encrypt, entityType, propertyName, level, success: true);
            
            return new EncryptionResult
            {
                Success = true,
                EncryptedValue = result,
                Level = level,
                IntegrityHash = integrityHash,
                MerkleRootHash = _merkleTree?.RootHash // 🔥 جديد
            };
        }
        catch (Exception ex)
        {
            LogAudit(AuditAction.Encrypt, entityType, propertyName, level, success: false, error: ex.Message);
            throw new SmartEncryptionException($"Failed to encrypt {entityType.Name}.{propertyName}", ex);
        }
    }

    /// <summary>
    /// فك التشفير مع كشف التلاعب والتكيف التلقائي
    /// </summary>
    public DecryptionResult DecryptSmart(string? encryptedValue, Type entityType, string propertyName, Type propertyType)
    {
        if (string.IsNullOrEmpty(encryptedValue))
            return DecryptionResult.Null();

        var key = GetPropertyKey(entityType, propertyName);
        
        try
        {
            // استخراج metadata
            var (ciphertext, level, storedHash) = UnwrapMetadata(encryptedValue);
            
            // فك التشفير
            var decrypted = level switch
            {
                EncryptionLevel.None => ciphertext,
                EncryptionLevel.Classical => DecryptClassical(ciphertext, key),
                EncryptionLevel.Hybrid => DecryptHybrid(ciphertext, key),
                EncryptionLevel.PostQuantum => DecryptPostQuantum(ciphertext, key),
                _ => DecryptClassical(ciphertext, key)
            };
            
            // التحقق من السلامة
            var currentHash = ComputeIntegrityHash(decrypted);
            var integrityValid = storedHash == null || storedHash.SequenceEqual(currentHash);
            
            if (!integrityValid)
            {
                // كشف تلاعب!
                HandleTamperDetection(entityType, propertyName, key);
            }
            
            // تحويل للنوع الأصلي
            var value = SmartDeserialize(decrypted, propertyType);
            
            LogAudit(AuditAction.Decrypt, entityType, propertyName, level, success: true);
            
            return new DecryptionResult
            {
                Success = true,
                Value = value,
                IntegrityValid = integrityValid,
                Level = level
            };
        }
        catch (CryptographicException ex)
        {
            // خطأ في فك التشفير = احتمال تلاعب
            return HandleDecryptionFailure(encryptedValue, entityType, propertyName, propertyType, key, ex);
        }
        catch (Exception ex)
        {
            LogAudit(AuditAction.Decrypt, entityType, propertyName, EncryptionLevel.Classical, success: false, error: ex.Message);
            throw new SmartEncryptionException($"Failed to decrypt {entityType.Name}.{propertyName}", ex);
        }
    }

    #endregion

    #region التكيف التلقائي

    /// <summary>
    /// الحصول على مستوى التشفير المتكيف
    /// </summary>
    private EncryptionLevel GetAdaptiveLevel(string key, Type propertyType)
    {
        // هل تم رفع المستوى مسبقاً؟
        if (_adaptedLevels.TryGetValue(key, out var adaptedLevel))
        {
            return adaptedLevel;
        }
        
        // تحديد المستوى بناءً على نوع البيانات
        var baseLevel = DetermineOptimalLevel(propertyType);
        
        return baseLevel;
    }

    /// <summary>
    /// تحديد المستوى الأمثل بناءً على نوع البيانات
    /// </summary>
    private EncryptionLevel DetermineOptimalLevel(Type propertyType)
    {
        // التواريخ: تشفير خفيف لكن مع حماية السلامة
        if (propertyType == typeof(DateTime) || 
            propertyType == typeof(DateTimeOffset) ||
            propertyType == typeof(DateOnly) ||
            propertyType == typeof(TimeOnly))
        {
            return _options.DateTimeEncryption;
        }
        
        // الأرقام: تشفير خفيف
        if (propertyType.IsPrimitive || 
            propertyType == typeof(decimal) ||
            propertyType == typeof(Guid))
        {
            return _options.NumericEncryption;
        }
        
        // النصوص: تشفير حسب الحساسية
        if (propertyType == typeof(string))
        {
            return _options.DefaultLevel;
        }
        
        // الباقي
        return _options.DefaultLevel;
    }

    /// <summary>
    /// رفع مستوى التشفير عند اكتشاف تلاعب
    /// </summary>
    private async Task EscalateEncryptionLevelAsync(string key, string reason)
    {
        await _adaptLock.WaitAsync();
        try
        {
            var currentLevel = _adaptedLevels.GetValueOrDefault(key, _options.DefaultLevel);
            var newLevel = EscalateLevel(currentLevel);
            
            if (newLevel != currentLevel)
            {
                _adaptedLevels[key] = newLevel;
                
                // إطلاق حدث التغيير
                EncryptionLevelChanged?.Invoke(this, new EncryptionLevelChangedEventArgs
                {
                    Key = key,
                    OldLevel = currentLevel,
                    NewLevel = newLevel,
                    Reason = reason,
                    Timestamp = DateTime.UtcNow
                });
                
                LogAudit(AuditAction.LevelEscalation, null, key, newLevel, 
                    success: true, error: $"Escalated from {currentLevel} due to: {reason}");
            }
        }
        finally
        {
            _adaptLock.Release();
        }
    }

    /// <summary>
    /// رفع المستوى للمستوى التالي - متوافق مع WebAssembly
    /// </summary>
    private EncryptionLevel EscalateLevel(EncryptionLevel current)
    {
        // ⚠️ في WebAssembly، لا نرفع فوق Classical لأن PQC غير مدعوم
        if (_hybridProvider == null)
        {
            // نبقى على Classical (الحد الأقصى في WASM)
            return EncryptionLevel.Classical;
        }
        
        // في البيئات الأخرى، نرفع عادياً
        return current switch
        {
            EncryptionLevel.None => EncryptionLevel.Classical,
            EncryptionLevel.Classical => EncryptionLevel.Hybrid,
            EncryptionLevel.Hybrid => EncryptionLevel.PostQuantum,
            EncryptionLevel.PostQuantum => EncryptionLevel.PostQuantum,
            _ => EncryptionLevel.Classical
        };
    }

    #endregion

    #region كشف التلاعب

    /// <summary>
    /// معالجة اكتشاف التلاعب
    /// </summary>
    private void HandleTamperDetection(Type entityType, string propertyName, string key)
    {
        // تسجيل المحاولة
        var attemptKey = $"{entityType.Name}.{propertyName}";
        var attempts = _tamperAttempts.AddOrUpdate(attemptKey, 1, (_, v) => v + 1);
        
        // إطلاق حدث التلاعب
        TamperDetected?.Invoke(this, new TamperDetectedEventArgs
        {
            EntityType = entityType,
            PropertyName = propertyName,
            AttemptCount = attempts,
            Timestamp = DateTime.UtcNow
        });
        
        LogAudit(AuditAction.TamperDetected, entityType, propertyName, EncryptionLevel.Classical,
            success: false, error: $"Tamper detected! Attempt #{attempts}");
        
        // رفع المستوى إذا تجاوز الحد
        if (attempts >= _options.TamperThreshold)
        {
            _ = EscalateEncryptionLevelAsync(key, $"Tamper threshold exceeded ({attempts} attempts)");
        }
    }

    /// <summary>
    /// معالجة فشل فك التشفير
    /// </summary>
    private DecryptionResult HandleDecryptionFailure(
        string encryptedValue, 
        Type entityType, 
        string propertyName, 
        Type propertyType,
        string key,
        Exception ex)
    {
        LogAudit(AuditAction.DecryptionFailed, entityType, propertyName, EncryptionLevel.Classical,
            success: false, error: ex.Message);
        
        // محاولة استرداد البيانات
        if (_options.EnableRecoveryMode)
        {
            var recovered = TryRecoverData(encryptedValue, key, propertyType);
            if (recovered != null)
            {
                LogAudit(AuditAction.DataRecovered, entityType, propertyName, EncryptionLevel.Classical,
                    success: true);
                
                // رفع المستوى للمستقبل
                _ = EscalateEncryptionLevelAsync(key, "Decryption failure triggered recovery");
                
                return new DecryptionResult
                {
                    Success = true,
                    Value = recovered,
                    IntegrityValid = false,
                    Recovered = true,
                    Level = EncryptionLevel.Classical
                };
            }
        }
        
        // رفع المستوى للمستقبل
        _ = EscalateEncryptionLevelAsync(key, $"Decryption failed: {ex.Message}");
        
        return new DecryptionResult
        {
            Success = false,
            Error = ex.Message,
            IntegrityValid = false
        };
    }

    /// <summary>
    /// محاولة استرداد البيانات
    /// </summary>
    private object? TryRecoverData(string encryptedValue, string key, Type propertyType)
    {
        // ⚠️ في WebAssembly، نحاول Classical فقط
        var levelsToTry = _hybridProvider == null 
            ? new[] { EncryptionLevel.Classical, EncryptionLevel.None }
            : new[] { EncryptionLevel.Classical, EncryptionLevel.Hybrid, EncryptionLevel.None };
        
        foreach (var level in levelsToTry)
        {
            try
            {
                var decrypted = level switch
                {
                    EncryptionLevel.Classical => DecryptClassical(encryptedValue, key),
                    EncryptionLevel.Hybrid => DecryptHybrid(encryptedValue, key),
                    _ => encryptedValue
                };
                
                return SmartDeserialize(decrypted, propertyType);
            }
            catch
            {
                continue;
            }
        }
        
        return null;
    }

    #endregion

    #region التسلسل الذكي

    /// <summary>
    /// تسلسل ذكي للقيم
    /// </summary>
    private static string SmartSerialize(object value, Type type)
    {
        return type switch
        {
            // التواريخ: تنسيق موحد وقصير
            _ when type == typeof(DateTime) => ((DateTime)value).ToString("O"),
            _ when type == typeof(DateTimeOffset) => ((DateTimeOffset)value).ToString("O"),
            _ when type == typeof(DateOnly) => ((DateOnly)value).ToString("O"),
            _ when type == typeof(TimeOnly) => ((TimeOnly)value).ToString("O"),
            
            // الأرقام
            _ when type == typeof(decimal) => ((decimal)value).ToString("G"),
            _ when type == typeof(Guid) => ((Guid)value).ToString("N"),
            
            // النصوص
            _ when type == typeof(string) => (string)value,
            
            // الباقي
            _ => value.ToString() ?? string.Empty
        };
    }

    /// <summary>
    /// فك تسلسل ذكي
    /// </summary>
    private static object? SmartDeserialize(string value, Type type)
    {
        if (string.IsNullOrEmpty(value))
            return type.IsValueType ? Activator.CreateInstance(type) : null;

        return type switch
        {
            _ when type == typeof(DateTime) => DateTime.Parse(value),
            _ when type == typeof(DateTimeOffset) => DateTimeOffset.Parse(value),
            _ when type == typeof(DateOnly) => DateOnly.Parse(value),
            _ when type == typeof(TimeOnly) => TimeOnly.Parse(value),
            _ when type == typeof(decimal) => decimal.Parse(value),
            _ when type == typeof(Guid) => Guid.Parse(value),
            _ when type == typeof(string) => value,
            _ when type == typeof(int) => int.Parse(value),
            _ when type == typeof(long) => long.Parse(value),
            _ when type == typeof(double) => double.Parse(value),
            _ when type == typeof(bool) => bool.Parse(value),
            _ => Convert.ChangeType(value, type)
        };
    }

    #endregion

    #region التشفير الداخلي

    private string EncryptClassical(string value, string key)
    {
        var layer = Manager.CreateEncryptionLayer(key);
        return Manager.EncryptFieldValue(value, layer);
    }

    private string DecryptClassical(string value, string key)
    {
        var layer = Manager.CreateEncryptionLayer(key);
        return Manager.DecryptFieldValue(value, layer);
    }

    private string EncryptHybrid(string value, string key)
    {
        if (_hybridProvider == null)
            return EncryptClassical(value, key);
        
        var pqcKeys = _options.KeyProvider?.GetPqcKeyPair();
        return _hybridProvider.EncryptHybrid(value, key, pqcKeys?.PublicKey);
    }

    private string DecryptHybrid(string value, string key)
    {
        if (_hybridProvider == null)
            return DecryptClassical(value, key);
        
        var pqcKeys = _options.KeyProvider?.GetPqcKeyPair();
        return _hybridProvider.DecryptHybrid(value, key, pqcKeys?.PrivateKey);
    }

    private string EncryptPostQuantum(string value, string key)
    {
        // استخدام Hybrid كأقصى مستوى متاح حالياً
        return EncryptHybrid(value, key);
    }

    private string DecryptPostQuantum(string value, string key)
    {
        return DecryptHybrid(value, key);
    }

    #endregion

    #region التحقق من السلامة

    private static byte[] ComputeIntegrityHash(string value)
    {
        return SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(value));
    }

    private static string WrapWithMetadata(string encrypted, EncryptionLevel level, byte[] hash)
    {
        // تنسيق: LEVEL:HASH:CIPHERTEXT
        var hashBase64 = Convert.ToBase64String(hash);
        return $"{(int)level}:{hashBase64}:{encrypted}";
    }

    private static (string Ciphertext, EncryptionLevel Level, byte[]? Hash) UnwrapMetadata(string wrapped)
    {
        var parts = wrapped.Split(':', 3);
        
        if (parts.Length == 3 && int.TryParse(parts[0], out var levelInt))
        {
            var level = (EncryptionLevel)levelInt;
            var hash = Convert.FromBase64String(parts[1]);
            var ciphertext = parts[2];
            return (ciphertext, level, hash);
        }
        
        // بيانات قديمة بدون metadata
        return (wrapped, EncryptionLevel.Classical, null);
    }

    #endregion

    #region التسجيل والتدقيق

    private void LogAudit(AuditAction action, Type? entityType, string propertyName, 
        EncryptionLevel level, bool success, string? error = null)
    {
        var log = new EncryptionAuditLog
        {
            Timestamp = DateTime.UtcNow,
            Action = action,
            EntityType = entityType?.Name ?? "Unknown",
            PropertyName = propertyName,
            EncryptionLevel = level,
            Success = success,
            Error = error
        };
        
        _auditLogs.Enqueue(log);
        
        // تنظيف السجلات القديمة
        while (_auditLogs.Count > _options.MaxAuditLogs)
        {
            _auditLogs.TryDequeue(out _);
        }
    }

    /// <summary>
    /// الحصول على سجلات التدقيق
    /// </summary>
    public IReadOnlyList<EncryptionAuditLog> GetAuditLogs()
    {
        return _auditLogs.ToArray();
    }

    /// <summary>
    /// الحصول على محاولات التلاعب
    /// </summary>
    public IReadOnlyDictionary<string, int> GetTamperAttempts()
    {
        return _tamperAttempts.ToDictionary(x => x.Key, x => x.Value);
    }

    /// <summary>
    /// الحصول على المستويات المتكيفة
    /// </summary>
    public IReadOnlyDictionary<string, EncryptionLevel> GetAdaptedLevels()
    {
        return _adaptedLevels.ToDictionary(x => x.Key, x => x.Value);
    }

    #endregion

    #region المساعدات

    private string GetPropertyKey(Type entityType, string propertyName)
    {
        return $"{entityType.Name}.{propertyName}";
    }

    #endregion

    #region التخلص

    public void Dispose()
    {
        _manager?.Dispose();
        _hybridProvider?.Dispose();
        _merkleTree?.Dispose(); // 🔥 جديد
        _adaptLock?.Dispose();
    }

    #endregion
}

#region النتائج والإعدادات

/// <summary>
/// إعدادات التشفير المتكيف
/// </summary>
public sealed class AdaptiveEncryptionOptions
{
    /// <summary>المستوى الافتراضي</summary>
    public EncryptionLevel DefaultLevel { get; set; } = EncryptionLevel.Classical;
    
    /// <summary>تشفير التواريخ (خفيف للأداء)</summary>
    public EncryptionLevel DateTimeEncryption { get; set; } = EncryptionLevel.Classical;
    
    /// <summary>تشفير الأرقام</summary>
    public EncryptionLevel NumericEncryption { get; set; } = EncryptionLevel.Classical;
    
    /// <summary>تفعيل PQC</summary>
    public bool EnablePqc { get; set; } = true;
    
    /// <summary>تفعيل وضع الاسترداد</summary>
    public bool EnableRecoveryMode { get; set; } = true;
    
    /// <summary>عتبة التلاعب لرفع المستوى</summary>
    public int TamperThreshold { get; set; } = 3;
    
    /// <summary>الحد الأقصى لسجلات التدقيق</summary>
    public int MaxAuditLogs { get; set; } = 10000;
    
    /// <summary>مزود المفاتيح</summary>
    public IEncryptionKeyProvider? KeyProvider { get; set; }
    
    /// <summary>تفعيل إجماع Merkle Tree</summary>
    public bool EnableMerkleConsensus { get; set; } = false;
    
    /// <summary>معاملات Vᵝε لاستخدامها مع Merkle Tree</summary>
    public VbeParameters? VbeParameters { get; set; }
    
    /// <summary>يتطلب التحقق من الإجماع قبل العمليات</summary>
    public bool RequireConsensusForOperations { get; set; } = true;
}

/// <summary>
/// نتيجة التشفير
/// </summary>
public sealed class EncryptionResult
{
    public bool Success { get; init; }
    public string? EncryptedValue { get; init; }
    public EncryptionLevel Level { get; init; }
    public byte[]? IntegrityHash { get; init; }
    public string? Error { get; init; }
    public byte[]? MerkleRootHash { get; init; } // 🔥 جديد
    
    public static EncryptionResult Null() => new() { Success = true, EncryptedValue = null };
}

/// <summary>
/// نتيجة فك التشفير
/// </summary>
public sealed class DecryptionResult
{
    public bool Success { get; init; }
    public object? Value { get; init; }
    public bool IntegrityValid { get; init; }
    public bool Recovered { get; init; }
    public EncryptionLevel Level { get; init; }
    public string? Error { get; init; }
    
    public static DecryptionResult Null() => new() { Success = true, Value = null, IntegrityValid = true };
}

/// <summary>
/// سجل التدقيق
/// </summary>
public sealed class EncryptionAuditLog
{
    public DateTime Timestamp { get; init; }
    public AuditAction Action { get; init; }
    public string EntityType { get; init; } = string.Empty;
    public string PropertyName { get; init; } = string.Empty;
    public EncryptionLevel EncryptionLevel { get; init; }
    public bool Success { get; init; }
    public string? Error { get; init; }
}

/// <summary>
/// أنواع إجراءات التدقيق
/// </summary>
public enum AuditAction
{
    Encrypt,
    Decrypt,
    DecryptionFailed,
    TamperDetected,
    LevelEscalation,
    DataRecovered,
    ConsensusFailure // 🔥 جديد
}

/// <summary>
/// حدث اكتشاف التلاعب
/// </summary>
public sealed class TamperDetectedEventArgs : EventArgs
{
    public Type EntityType { get; init; } = null!;
    public string PropertyName { get; init; } = string.Empty;
    public int AttemptCount { get; init; }
    public DateTime Timestamp { get; init; }
}

/// <summary>
/// حدث تغيير مستوى التشفير
/// </summary>
public sealed class EncryptionLevelChangedEventArgs : EventArgs
{
    public string Key { get; init; } = string.Empty;
    public EncryptionLevel OldLevel { get; init; }
    public EncryptionLevel NewLevel { get; init; }
    public string Reason { get; init; } = string.Empty;
    public DateTime Timestamp { get; init; }
}

/// <summary>
/// استثناء التشفير الذكي
/// </summary>
public sealed class SmartEncryptionException : Exception
{
    public SmartEncryptionException(string message) : base(message) { }
    public SmartEncryptionException(string message, Exception inner) : base(message, inner) { }
}

#endregion
