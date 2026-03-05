namespace EntityCrypt.EFCore.Attributes;

/// <summary>
/// مستوى التشفير
/// </summary>
public enum EncryptionLevel
{
    /// <summary>بدون تشفير</summary>
    None = 0,
    
    /// <summary>تشفير كلاسيكي (AES-256)</summary>
    Classical = 1,
    
    /// <summary>تشفير هجين (AES-256 + ML-KEM)</summary>
    Hybrid = 2,
    
    /// <summary>تشفير PQC فقط (للمستقبل)</summary>
    PostQuantum = 3
}

/// <summary>
/// سمة لتشفير حقل محدد
/// </summary>
[AttributeUsage(AttributeTargets.Property, AllowMultiple = false)]
public sealed class EncryptedAttribute : Attribute
{
    /// <summary>مستوى التشفير</summary>
    public EncryptionLevel Level { get; set; } = EncryptionLevel.Classical;
    
    /// <summary>هل يتم تشفير اسم الحقل أيضاً؟</summary>
    public bool EncryptFieldName { get; set; } = false;
    
    /// <summary>هل هذا حقل قابل للبحث (يستخدم hash للمقارنة)؟</summary>
    public bool Searchable { get; set; } = false;
}

/// <summary>
/// سمة لتشفير جدول كامل
/// </summary>
[AttributeUsage(AttributeTargets.Class, AllowMultiple = false)]
public sealed class EncryptedTableAttribute : Attribute
{
    /// <summary>مستوى التشفير الافتراضي للحقول</summary>
    public EncryptionLevel DefaultLevel { get; set; } = EncryptionLevel.Classical;
    
    /// <summary>هل يتم تشفير اسم الجدول؟</summary>
    public bool EncryptTableName { get; set; } = true;
    
    /// <summary>هل يتم تشفير أسماء الحقول؟</summary>
    public bool EncryptFieldNames { get; set; } = true;
    
    /// <summary>هل يتم تشفير المفاتيح الأساسية (PK)؟</summary>
    public bool EncryptPrimaryKeys { get; set; } = false;
    
    /// <summary>هل يتم تشفير المفاتيح الخارجية (FK)؟</summary>
    public bool EncryptForeignKeys { get; set; } = false;
}

/// <summary>
/// سمة لتشفير قاعدة البيانات بالكامل
/// </summary>
[AttributeUsage(AttributeTargets.Class, AllowMultiple = false)]
public sealed class EncryptedDatabaseAttribute : Attribute
{
    /// <summary>مستوى التشفير الافتراضي</summary>
    public EncryptionLevel DefaultLevel { get; set; } = EncryptionLevel.Classical;
    
    /// <summary>هل يتم تشفير جميع الجداول؟</summary>
    public bool EncryptAllTables { get; set; } = true;
    
    /// <summary>هل يتم تشفير جميع الحقول؟</summary>
    public bool EncryptAllFields { get; set; } = true;
}

/// <summary>
/// سمة لاستثناء حقل من التشفير
/// </summary>
[AttributeUsage(AttributeTargets.Property, AllowMultiple = false)]
public sealed class NoEncryptAttribute : Attribute
{
}

/// <summary>
/// سمة لتحديد مفتاح تشفير مخصص لكيان
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Property, AllowMultiple = false)]
public sealed class EncryptionKeyAttribute : Attribute
{
    /// <summary>اسم المفتاح (يُستخدم للبحث في KeyProvider)</summary>
    public string KeyName { get; }
    
    public EncryptionKeyAttribute(string keyName)
    {
        KeyName = keyName;
    }
}
