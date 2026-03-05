using System.Reflection;
using EntityCrypt.Core.Encryption;
using EntityCrypt.Core.Encryption.PostQuantum;
using EntityCrypt.EFCore.Attributes;
using EntityCrypt.EFCore.Configuration;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;

namespace EntityCrypt.EFCore.Context;

/// <summary>
/// خدمة التشفير الشفاف للكيانات - النسخة الذكية المتكيفة
/// </summary>
public sealed class EntityEncryptionService : IDisposable
{
    private readonly EncryptionOptions _options;
    private readonly AdaptiveEncryptionService _adaptiveService;
    private readonly Dictionary<Type, EntityEncryptionMetadata> _metadataCache = new();
    private readonly object _lock = new();

    public EntityEncryptionService(EncryptionOptions options)
    {
        _options = options;
        
        // ⚠️ تعطيل PQC في WebAssembly - ML-KEM غير مدعوم
        var enablePqc = options.DefaultLevel >= EncryptionLevel.Hybrid && !IsRunningInWebAssembly();
        
        _adaptiveService = new AdaptiveEncryptionService(new AdaptiveEncryptionOptions
        {
            DefaultLevel = options.DefaultLevel,
            DateTimeEncryption = EncryptionLevel.Classical, // تشفير التواريخ بكفاءة
            NumericEncryption = EncryptionLevel.Classical,
            EnablePqc = enablePqc,  // ⚠️ مُعطّل في WASM
            EnableRecoveryMode = true,
            TamperThreshold = 3,
            KeyProvider = options.KeyProvider
        });
        
        // الاشتراك في أحداث التكيف
        _adaptiveService.TamperDetected += OnTamperDetected;
        _adaptiveService.EncryptionLevelChanged += OnLevelChanged;
        
        // تسجيل حالة PQC
        if (!enablePqc && options.DefaultLevel >= EncryptionLevel.Hybrid)
        {
            Console.WriteLine("⚠️ [EntityCrypt] PQC disabled in WebAssembly - using Classical encryption only");
        }
    }
    
    /// <summary>
    /// التحقق من بيئة WebAssembly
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

    #region الأحداث

    /// <summary>
    /// حدث اكتشاف التلاعب
    /// </summary>
    public event EventHandler<TamperDetectedEventArgs>? TamperDetected;
    
    /// <summary>
    /// حدث تغيير مستوى التشفير
    /// </summary>
    public event EventHandler<EncryptionLevelChangedEventArgs>? EncryptionLevelChanged;

    private void OnTamperDetected(object? sender, TamperDetectedEventArgs e)
    {
        TamperDetected?.Invoke(this, e);
        
        // تسجيل في Console للتطوير
        Console.WriteLine($"⚠️ [TAMPER DETECTED] {e.EntityType.Name}.{e.PropertyName} - Attempt #{e.AttemptCount}");
    }

    private void OnLevelChanged(object? sender, EncryptionLevelChangedEventArgs e)
    {
        EncryptionLevelChanged?.Invoke(this, e);
        
        Console.WriteLine($"🔒 [LEVEL ESCALATED] {e.Key}: {e.OldLevel} → {e.NewLevel} | Reason: {e.Reason}");
    }

    #endregion

    #region التشفير الذكي للكيانات

    /// <summary>
    /// تشفير كيان قبل الحفظ - ذكي ومتكيف
    /// </summary>
    public void EncryptEntity(EntityEntry entry)
    {
        var entityType = entry.Entity.GetType();
        
        if (_options.ExcludedEntities.Contains(entityType))
            return;

        var metadata = GetOrCreateMetadata(entityType);
        
        if (!metadata.ShouldEncrypt)
            return;

        foreach (var property in metadata.EncryptedProperties)
        {
            var currentValue = entry.Property(property.Name).CurrentValue;
            
            if (currentValue == null)
                continue;

            // استخدام التشفير الذكي
            var result = _adaptiveService.EncryptSmart(
                currentValue, 
                entityType, 
                property.Name,
                property.PropertyInfo.PropertyType);
            
            if (result.Success && result.EncryptedValue != null)
            {
                // التخزين كنص مشفر
                if (property.PropertyInfo.PropertyType == typeof(string))
                {
                    entry.Property(property.Name).CurrentValue = result.EncryptedValue;
                }
                else
                {
                    // للأنواع الأخرى: نخزن في خاصية shadow أو نحول للنص
                    entry.Property(property.Name).CurrentValue = result.EncryptedValue;
                }
            }
        }
    }

    /// <summary>
    /// فك تشفير كيان بعد القراءة - مع كشف التلاعب
    /// </summary>
    public void DecryptEntity(object entity)
    {
        var entityType = entity.GetType();
        
        if (_options.ExcludedEntities.Contains(entityType))
            return;

        var metadata = GetOrCreateMetadata(entityType);
        
        if (!metadata.ShouldEncrypt)
            return;

        foreach (var property in metadata.EncryptedProperties)
        {
            var currentValue = property.PropertyInfo.GetValue(entity);
            
            if (currentValue == null)
                continue;

            var stringValue = currentValue.ToString();
            
            if (string.IsNullOrEmpty(stringValue))
                continue;

            try
            {
                // استخدام فك التشفير الذكي
                var result = _adaptiveService.DecryptSmart(
                    stringValue,
                    entityType,
                    property.Name,
                    property.PropertyInfo.PropertyType);
                
                if (result.Success)
                {
                    property.PropertyInfo.SetValue(entity, result.Value);
                    
                    if (!result.IntegrityValid)
                    {
                        Console.WriteLine($"⚠️ Integrity check failed for {entityType.Name}.{property.Name}");
                    }
                    
                    if (result.Recovered)
                    {
                        Console.WriteLine($"🔄 Data recovered for {entityType.Name}.{property.Name}");
                    }
                }
            }
            catch
            {
                // القيمة قد تكون غير مشفرة (legacy data)
            }
        }
    }

    #endregion

    #region بناء Metadata

    private EntityEncryptionMetadata GetOrCreateMetadata(Type entityType)
    {
        lock (_lock)
        {
            if (_metadataCache.TryGetValue(entityType, out var cached))
                return cached;

            var metadata = BuildMetadata(entityType);
            _metadataCache[entityType] = metadata;
            return metadata;
        }
    }

    private EntityEncryptionMetadata BuildMetadata(Type entityType)
    {
        var tableAttr = entityType.GetCustomAttribute<EncryptedTableAttribute>();
        var dbAttr = entityType.GetCustomAttribute<EncryptedDatabaseAttribute>();
        
        var shouldEncrypt = tableAttr != null || dbAttr != null || _options.EncryptFieldNames;
        var defaultLevel = tableAttr?.DefaultLevel ?? dbAttr?.DefaultLevel ?? _options.DefaultLevel;

        var encryptedProperties = new List<PropertyEncryptionInfo>();

        foreach (var prop in entityType.GetProperties())
        {
            var encryptAttr = prop.GetCustomAttribute<EncryptedAttribute>();
            var noEncryptAttr = prop.GetCustomAttribute<NoEncryptAttribute>();
            
            // استثناء صريح
            if (noEncryptAttr != null)
                continue;

            var excludeKey = $"{entityType.Name}.{prop.Name}";
            if (_options.ExcludedProperties.Contains(excludeKey))
                continue;

            // تحديد مستوى التشفير
            EncryptionLevel level;
            bool shouldEncryptProperty;

            if (encryptAttr != null)
            {
                level = encryptAttr.Level;
                shouldEncryptProperty = true;
            }
            else if (tableAttr != null)
            {
                // تشفير جميع الحقول بما فيها التواريخ!
                level = GetOptimalLevelForType(prop.PropertyType, defaultLevel);
                shouldEncryptProperty = true;
            }
            else
            {
                level = defaultLevel;
                shouldEncryptProperty = false;
            }

            // استثناء PK/FK إذا لم يُطلب تشفيرها
            if (IsPrimaryKey(prop) && !_options.EncryptPrimaryKeys)
                continue;
                
            if (IsForeignKey(prop) && _options.PreserveRelationships)
                continue;

            // قبول جميع الأنواع القابلة للتحويل لنص
            if (shouldEncryptProperty && CanEncryptType(prop.PropertyType))
            {
                encryptedProperties.Add(new PropertyEncryptionInfo
                {
                    Name = prop.Name,
                    PropertyInfo = prop,
                    Level = level,
                    Searchable = encryptAttr?.Searchable ?? false
                });
            }
        }

        return new EntityEncryptionMetadata
        {
            EntityType = entityType,
            ShouldEncrypt = shouldEncrypt && encryptedProperties.Count > 0,
            DefaultLevel = defaultLevel,
            EncryptedProperties = encryptedProperties,
            EncryptTableName = tableAttr?.EncryptTableName ?? _options.EncryptTableNames,
            EncryptFieldNames = tableAttr?.EncryptFieldNames ?? _options.EncryptFieldNames
        };
    }

    /// <summary>
    /// تحديد المستوى الأمثل لنوع البيانات
    /// </summary>
    private static EncryptionLevel GetOptimalLevelForType(Type type, EncryptionLevel defaultLevel)
    {
        // التواريخ: تشفير كلاسيكي (سريع) مع حماية السلامة
        if (type == typeof(DateTime) || 
            type == typeof(DateTimeOffset) ||
            type == typeof(DateOnly) ||
            type == typeof(TimeOnly) ||
            type == typeof(DateTime?) ||
            type == typeof(DateTimeOffset?))
        {
            return EncryptionLevel.Classical;
        }
        
        // الأرقام: تشفير كلاسيكي
        if (type.IsPrimitive || 
            type == typeof(decimal) ||
            type == typeof(Guid) ||
            Nullable.GetUnderlyingType(type)?.IsPrimitive == true)
        {
            return EncryptionLevel.Classical;
        }
        
        return defaultLevel;
    }

    /// <summary>
    /// هل يمكن تشفير هذا النوع؟
    /// </summary>
    private static bool CanEncryptType(Type type)
    {
        // Nullable types
        var underlyingType = Nullable.GetUnderlyingType(type);
        if (underlyingType != null)
            type = underlyingType;
        
        return type == typeof(string) ||
               type == typeof(DateTime) ||
               type == typeof(DateTimeOffset) ||
               type == typeof(DateOnly) ||
               type == typeof(TimeOnly) ||
               type == typeof(Guid) ||
               type == typeof(decimal) ||
               type.IsPrimitive;
    }

    private static bool IsPrimaryKey(PropertyInfo prop)
    {
        return prop.Name == "Id" || 
               prop.Name == $"{prop.DeclaringType?.Name}Id" ||
               prop.GetCustomAttribute<System.ComponentModel.DataAnnotations.KeyAttribute>() != null;
    }

    private static bool IsForeignKey(PropertyInfo prop)
    {
        // FK عادة ينتهي بـ Id ويوجد navigation property مقابل
        return prop.Name.EndsWith("Id") && 
               prop.Name != "Id" &&
               prop.PropertyType == typeof(int) || prop.PropertyType == typeof(int?) ||
               prop.PropertyType == typeof(Guid) || prop.PropertyType == typeof(Guid?);
    }

    #endregion

    #region الوصول للسجلات

    /// <summary>
    /// الحصول على سجلات التدقيق
    /// </summary>
    public IReadOnlyList<EncryptionAuditLog> GetAuditLogs() => _adaptiveService.GetAuditLogs();

    /// <summary>
    /// الحصول على محاولات التلاعب
    /// </summary>
    public IReadOnlyDictionary<string, int> GetTamperAttempts() => _adaptiveService.GetTamperAttempts();

    /// <summary>
    /// الحصول على المستويات المتكيفة
    /// </summary>
    public IReadOnlyDictionary<string, EncryptionLevel> GetAdaptedLevels() => _adaptiveService.GetAdaptedLevels();

    #endregion

    public void Dispose()
    {
        _adaptiveService?.Dispose();
        GC.SuppressFinalize(this);
    }
}

/// <summary>
/// بيانات وصفية لتشفير الكيان
/// </summary>
internal sealed class EntityEncryptionMetadata
{
    public Type EntityType { get; init; } = null!;
    public bool ShouldEncrypt { get; init; }
    public EncryptionLevel DefaultLevel { get; init; }
    public List<PropertyEncryptionInfo> EncryptedProperties { get; init; } = new();
    public bool EncryptTableName { get; init; }
    public bool EncryptFieldNames { get; init; }
}

/// <summary>
/// معلومات تشفير الحقل
/// </summary>
internal sealed class PropertyEncryptionInfo
{
    public string Name { get; init; } = null!;
    public PropertyInfo PropertyInfo { get; init; } = null!;
    public EncryptionLevel Level { get; init; }
    public bool Searchable { get; init; }
}
