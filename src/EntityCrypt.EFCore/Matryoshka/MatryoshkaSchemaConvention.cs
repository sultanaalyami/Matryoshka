using System.Reflection;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.Metadata.Conventions;

namespace EntityCrypt.EFCore.Matryoshka;

/// <summary>
/// Convention تُطبّق تشفير أسماء الجداول والأعمدة تلقائياً على كل Entity في النموذج.
/// تعمل مع EF Core Conventions API لضمان توافق كامل مع الهجرات.
/// تتكيف تلقائياً مع مزود قاعدة البيانات (SQL Server, SQLite, PostgreSQL, MySQL...).
/// </summary>
internal sealed class MatryoshkaSchemaConvention :
    IModelFinalizingConvention
{
    private readonly MatryoshkaOptions _options;
    private readonly MatryoshkaColumnTypeResolver _columnTypes;

    public MatryoshkaSchemaConvention(MatryoshkaOptions options, MatryoshkaColumnTypeResolver columnTypes)
    {
        _options = options;
        _columnTypes = columnTypes;
    }

    public void ProcessModelFinalizing(
        IConventionModelBuilder modelBuilder,
        IConventionContext<IConventionModelBuilder> context)
    {
        foreach (var entityType in modelBuilder.Metadata.GetEntityTypes())
        {
            var clrType = entityType.ClrType;

            // استثناء جداول EF Core الداخلية (مثل __EFMigrationsHistory)
            // EF Core يستخدم هذه الجداول داخلياً بأسمائها الأصلية المُبرمجة
            if (IsEfCoreInternalEntity(entityType))
                continue;

            // تجاوز الكيانات المستثناة عبر Attribute
            if (clrType.GetCustomAttribute<MatryoshkaExcludeAttribute>() != null)
                continue;

            // تجاوز الكيانات المستثناة عبر Options
            if (_options.ExcludedEntities.Contains(clrType))
                continue;

            // تشفير اسم الجدول (مع حماية من التشفير المزدوج)
            if (ShouldEncryptTableName(clrType))
            {
                var originalTableName = entityType.GetTableName();
                if (!string.IsNullOrEmpty(originalTableName) && !IsAlreadyEncryptedTableName(originalTableName))
                {
                    var encryptedName = MatryoshkaSchemaEncryptor.EncryptTableName(
                        originalTableName, _options.MasterKey);
                    entityType.SetTableName(encryptedName);
                }
            }

            // تشفير أسماء الأعمدة
            if (ShouldEncryptColumnNames(clrType))
            {
                var tableName = entityType.GetTableName() ?? clrType.Name;

                foreach (var property in entityType.GetProperties())
                {
                    var propInfo = property.PropertyInfo;

                    // تجاوز الحقول المستثناة عبر Attribute
                    if (propInfo?.GetCustomAttribute<MatryoshkaExcludePropertyAttribute>() != null)
                        continue;

                    // تجاوز الحقول المستثناة عبر Options
                    var excludeKey = $"{clrType.FullName}.{property.Name}";
                    if (_options.ExcludedProperties.Contains(excludeKey))
                        continue;

                    // أسماء أعمدة PK/FK تُشفَّر دائماً — تشفير الاسم لا يؤثر على العلاقات
                    // لأن EF Core يولّد SQL من metadata النموذج وليس من الأسماء الحرفية.
                    // PreserveRelationships يتحكم فقط بتشفير القيم (في القسم التالي).

                    var originalColumnName = property.GetColumnName();
                    if (!string.IsNullOrEmpty(originalColumnName) && !IsAlreadyEncryptedColumnName(originalColumnName))
                    {
                        var encryptedColName = MatryoshkaSchemaEncryptor.EncryptColumnName(
                            originalColumnName, clrType.Name, _options.MasterKey);
                        property.SetColumnName(encryptedColName);
                    }
                }
            }

            // تشفير القيم عبر ValueConverter (يتجنب InvalidCastException)
            if (_options.EncryptValues)
            {
                // تجميع الحقول المفهرسة — تستخدم تشفيراً حتمياً للتوافق مع الفهارس
                var indexedPropertyNames = new HashSet<string>();
                foreach (var index in entityType.GetIndexes())
                {
                    foreach (var indexProp in index.Properties)
                        indexedPropertyNames.Add(indexProp.Name);
                }

                foreach (var property in entityType.GetProperties())
                {
                    var propInfo = property.PropertyInfo;
                    if (propInfo == null) continue;

                    // تجاوز المستثنيات
                    if (propInfo.GetCustomAttribute<MatryoshkaExcludePropertyAttribute>() != null)
                        continue;
                    if (_options.ExcludedProperties.Contains($"{clrType.FullName}.{property.Name}"))
                        continue;

                    // الحفاظ على قيم PK/FK (الأسماء مُشفَّرة دائماً — القيم فقط تبقى نصية لضمان عمل JOINs)
                    if (_options.PreserveRelationships && (property.IsPrimaryKey() || property.IsForeignKey()))
                        continue;
                    if (!_options.EncryptPrimaryKeys && property.IsPrimaryKey())
                        continue;

                    var propertyType = propInfo.PropertyType;
                    var underlyingType = Nullable.GetUnderlyingType(propertyType) ?? propertyType;

                    if (!IsEncryptableType(underlyingType))
                        continue;

                    // تحديد نوع التشفير لهذا الحقل
                    var encType = ResolveEncryptionType(clrType, propInfo);

                    // الحقول المفهرسة: تشفير حتمي + nvarchar(450)
                    // نفس المدخل → نفس النتيجة = الفهارس والاستعلامات تعمل
                    if (indexedPropertyNames.Contains(property.Name))
                    {
                        var deterministicConverter = MatryoshkaValueConverterFactory.CreateDeterministic(
                            propertyType, _options.MasterKey, encType, _options.PqcSharedSecret);
                        if (deterministicConverter != null)
                        {
                            property.SetValueConverter(deterministicConverter);
                            property.SetColumnType(_columnTypes.IndexedColumnType);
                        }
                        continue;
                    }

                    // الحقول العادية: تشفير عشوائي + nvarchar(max)
                    var converter = MatryoshkaValueConverterFactory.Create(
                        propertyType, _options.MasterKey, encType, _options.PqcSharedSecret);

                    if (converter != null)
                    {
                        property.SetValueConverter(converter);
                        property.SetColumnType(_columnTypes.MaxColumnType);
                    }
                }
            }
        }
    }

    private bool ShouldEncryptTableName(Type clrType)
    {
        var attr = clrType.GetCustomAttribute<MatryoshkaEncryptionAttribute>();
        if (attr?.EncryptTableName.HasValue == true)
            return attr.EncryptTableName.Value;
        return _options.EncryptTableNames;
    }

    private bool ShouldEncryptColumnNames(Type clrType)
    {
        var attr = clrType.GetCustomAttribute<MatryoshkaEncryptionAttribute>();
        if (attr?.EncryptColumnNames.HasValue == true)
            return attr.EncryptColumnNames.Value;
        return _options.EncryptColumnNames;
    }

    private static bool IsEncryptableType(Type type)
    {
        return type == typeof(string) ||
               type == typeof(DateTime) ||
               type == typeof(DateTimeOffset) ||
               type == typeof(DateOnly) ||
               type == typeof(TimeOnly) ||
               type == typeof(Guid) ||
               type == typeof(decimal) ||
               type == typeof(double) ||
               type == typeof(float) ||
               type == typeof(bool) ||
               type == typeof(int) ||
               type == typeof(long) ||
               type == typeof(short) ||
               type == typeof(byte);
    }

    /// <summary>
    /// تحديد نوع التشفير لحقل محدد (Attribute → Entity Override → Default)
    /// </summary>
    private MatryoshkaEncryptionType ResolveEncryptionType(Type entityType, PropertyInfo propInfo)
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

    /// <summary>
    /// التحقق مما إذا كان الكيان جدولاً داخلياً لـ EF Core يجب استثناؤه.
    /// EF Core يدير هذه الجداول داخلياً بأسماء ثابتة مُبرمجة،
    /// وتشفير أسمائها يُسبب عدم تطابق بين CREATE TABLE و INSERT.
    /// </summary>
    private static bool IsEfCoreInternalEntity(Microsoft.EntityFrameworkCore.Metadata.IConventionEntityType entityType)
    {
        var tableName = entityType.GetTableName();

        // جداول EF Core الداخلية تبدأ بـ __ (مثل __EFMigrationsHistory)
        if (tableName != null && tableName.StartsWith("__", StringComparison.Ordinal))
            return true;

        // التحقق من namespace الكيان (جداول EF Core الداخلية)
        var clrType = entityType.ClrType;
        var ns = clrType.FullName ?? clrType.Name;
        if (ns.StartsWith("Microsoft.EntityFrameworkCore", StringComparison.Ordinal))
            return true;

        return false;
    }

    /// <summary>
    /// التحقق مما إذا كان اسم الجدول مُشفّرًا مسبقًا.
    /// يمنع التشفير المزدوج عندما يُعاد بناء النموذج (EF Core يعيد تشغيل Conventions).
    /// </summary>
    private static bool IsAlreadyEncryptedTableName(string tableName)
    {
        return tableName.StartsWith("mt_", StringComparison.Ordinal);
    }

    /// <summary>
    /// التحقق مما إذا كان اسم العمود مُشفّرًا مسبقًا.
    /// </summary>
    private static bool IsAlreadyEncryptedColumnName(string columnName)
    {
        return columnName.StartsWith("mc_", StringComparison.Ordinal);
    }
}
