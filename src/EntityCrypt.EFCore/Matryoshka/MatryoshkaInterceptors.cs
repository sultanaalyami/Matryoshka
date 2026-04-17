using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace EntityCrypt.EFCore.Matryoshka;

/// <summary>
/// Interceptor يشفر قيم الحقول تلقائياً قبل الحفظ في قاعدة البيانات.
/// </summary>
internal sealed class MatryoshkaValueEncryptInterceptor : SaveChangesInterceptor
{
    private readonly MatryoshkaOptions _options;

    public MatryoshkaValueEncryptInterceptor(MatryoshkaOptions options)
    {
        _options = options;
    }

    public override InterceptionResult<int> SavingChanges(
        DbContextEventData eventData, InterceptionResult<int> result)
    {
        if (_options.EncryptValues)
            EncryptAllEntries(eventData.Context);
        return base.SavingChanges(eventData, result);
    }

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData, InterceptionResult<int> result,
        CancellationToken cancellationToken = default)
    {
        if (_options.EncryptValues)
            EncryptAllEntries(eventData.Context);
        return base.SavingChangesAsync(eventData, result, cancellationToken);
    }

    private void EncryptAllEntries(DbContext? context)
    {
        if (context == null) return;

        var entries = context.ChangeTracker.Entries()
            .Where(e => e.State == EntityState.Added || e.State == EntityState.Modified);

        foreach (var entry in entries)
        {
            var clrType = entry.Entity.GetType();

            if (clrType.GetCustomAttribute<MatryoshkaExcludeAttribute>() != null)
                continue;
            if (_options.ExcludedEntities.Contains(clrType))
                continue;

            foreach (var prop in entry.Properties)
            {
                if (prop.CurrentValue == null) continue;
                if (prop.Metadata.PropertyInfo == null) continue;

                var propInfo = prop.Metadata.PropertyInfo;

                if (propInfo.GetCustomAttribute<MatryoshkaExcludePropertyAttribute>() != null)
                    continue;
                if (_options.ExcludedProperties.Contains($"{clrType.FullName}.{propInfo.Name}"))
                    continue;

                // الحفاظ على قيم PK/FK — الأسماء مُشفَّرة في Convention، القيم تبقى لضمان عمل العلاقات
                if (_options.PreserveRelationships && (prop.Metadata.IsPrimaryKey() || prop.Metadata.IsForeignKey()))
                    continue;
                if (!_options.EncryptPrimaryKeys && prop.Metadata.IsPrimaryKey())
                    continue;

                var encType = ResolveEncryptionType(clrType, propInfo);
                if (encType == null) continue; // EncryptionLevel.None

                var plainText = SerializeValue(prop.CurrentValue, propInfo.PropertyType);
                if (plainText == null) continue;

                var encrypted = MatryoshkaValueCryptor.Encrypt(plainText, _options.MasterKey, encType.Value);

                // تخزين كنص مشفر
                if (propInfo.PropertyType == typeof(string))
                {
                    prop.CurrentValue = encrypted;
                }
                else
                {
                    // الأنواع غير النصية: يتم تخزينها كنص مشفر (العمود nvarchar(max) من Convention)
                    prop.CurrentValue = encrypted;
                }
            }
        }
    }

    private MatryoshkaEncryptionType? ResolveEncryptionType(Type entityType, PropertyInfo propInfo)
    {
        // أولوية 1: Attribute على الحقل
        var propAttr = propInfo.GetCustomAttribute<MatryoshkaPropertyEncryptionAttribute>();
        if (propAttr != null) return propAttr.EncryptionType;

        // أولوية 2: Attribute على الكيان
        var entityAttr = entityType.GetCustomAttribute<MatryoshkaEncryptionAttribute>();
        if (entityAttr != null) return entityAttr.EncryptionType;

        // أولوية 3: Override في Options
        if (_options.EntityEncryptionOverrides.TryGetValue(entityType, out var overrideType))
            return overrideType;

        // أولوية 4: الافتراضي
        return _options.DefaultEncryptionType;
    }

    private static string? SerializeValue(object value, Type type)
    {
        var underlying = Nullable.GetUnderlyingType(type) ?? type;
        return underlying switch
        {
            _ when underlying == typeof(string) => (string)value,
            _ when underlying == typeof(DateTime) => ((DateTime)value).ToString("O"),
            _ when underlying == typeof(DateTimeOffset) => ((DateTimeOffset)value).ToString("O"),
            _ when underlying == typeof(DateOnly) => ((DateOnly)value).ToString("O"),
            _ when underlying == typeof(TimeOnly) => ((TimeOnly)value).ToString("O"),
            _ when underlying == typeof(Guid) => ((Guid)value).ToString("N"),
            _ when underlying == typeof(decimal) => ((decimal)value).ToString("G"),
            _ when underlying == typeof(bool) => value.ToString(),
            _ when underlying.IsPrimitive => value.ToString(),
            _ => null
        };
    }
}

/// <summary>
/// Interceptor يفك تشفير قيم الحقول تلقائياً عند القراءة من قاعدة البيانات.
/// </summary>
internal sealed class MatryoshkaValueDecryptInterceptor : IMaterializationInterceptor
{
    private readonly MatryoshkaOptions _options;

    public MatryoshkaValueDecryptInterceptor(MatryoshkaOptions options)
    {
        _options = options;
    }

    public object InitializedInstance(
        MaterializationInterceptionData materializationData, object entity)
    {
        if (!_options.EncryptValues)
            return entity;

        var clrType = entity.GetType();
        if (clrType.GetCustomAttribute<MatryoshkaExcludeAttribute>() != null)
            return entity;
        if (_options.ExcludedEntities.Contains(clrType))
            return entity;

        foreach (var prop in clrType.GetProperties(BindingFlags.Public | BindingFlags.Instance))
        {
            if (!prop.CanRead || !prop.CanWrite) continue;
            if (prop.GetCustomAttribute<MatryoshkaExcludePropertyAttribute>() != null) continue;
            if (_options.ExcludedProperties.Contains($"{clrType.FullName}.{prop.Name}")) continue;

            var value = prop.GetValue(entity);
            if (value == null) continue;

            // الحقول المشفرة تكون نصوصاً تبدأ بالبادئة
            var stringValue = value.ToString();
            if (string.IsNullOrEmpty(stringValue) || !MatryoshkaValueCryptor.IsEncryptedValue(stringValue))
                continue;

            try
            {
                var decrypted = MatryoshkaValueCryptor.Decrypt(stringValue, _options.MasterKey);
                var converted = DeserializeValue(decrypted, prop.PropertyType);
                if (converted != null)
                {
                    prop.SetValue(entity, converted);
                }
            }
            catch
            {
                // القيمة قد تكون غير مشفرة (بيانات قديمة) - نتركها كما هي
            }
        }

        return entity;
    }

    public InterceptionResult<object> CreatingInstance(
        MaterializationInterceptionData materializationData, InterceptionResult<object> result) => result;

    public object CreatedInstance(
        MaterializationInterceptionData materializationData, object entity) => entity;

    public InterceptionResult<object> InitializingInstance(
        MaterializationInterceptionData materializationData, object entity,
        InterceptionResult<object> result) => result;

    private static object? DeserializeValue(string value, Type type)
    {
        var underlying = Nullable.GetUnderlyingType(type) ?? type;

        if (string.IsNullOrEmpty(value))
            return underlying.IsValueType ? Activator.CreateInstance(type) : null;

        try
        {
            return underlying switch
            {
                _ when underlying == typeof(string) => value,
                _ when underlying == typeof(DateTime) => DateTime.Parse(value),
                _ when underlying == typeof(DateTimeOffset) => DateTimeOffset.Parse(value),
                _ when underlying == typeof(DateOnly) => DateOnly.Parse(value),
                _ when underlying == typeof(TimeOnly) => TimeOnly.Parse(value),
                _ when underlying == typeof(Guid) => Guid.Parse(value),
                _ when underlying == typeof(decimal) => decimal.Parse(value),
                _ when underlying == typeof(int) => int.Parse(value),
                _ when underlying == typeof(long) => long.Parse(value),
                _ when underlying == typeof(double) => double.Parse(value),
                _ when underlying == typeof(float) => float.Parse(value),
                _ when underlying == typeof(bool) => bool.Parse(value),
                _ when underlying == typeof(short) => short.Parse(value),
                _ when underlying == typeof(byte) => byte.Parse(value),
                _ => Convert.ChangeType(value, underlying)
            };
        }
        catch
        {
            return underlying.IsValueType ? Activator.CreateInstance(type) : null;
        }
    }
}
