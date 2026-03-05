namespace EntityCrypt.EFCore.Matryoshka;

/// <summary>
/// تحديد نوع تشفير مخصص لكيان (موديل) محدد، يتجاوز الإعداد الافتراضي في UseMatryoshka.
/// <example>
/// <code>
/// [MatryoshkaEncryption(MatryoshkaEncryptionType.Hybrid)]
/// public class SensitiveDocument
/// {
///     public int Id { get; set; }
///     public string Content { get; set; }
/// }
/// </code>
/// </example>
/// </summary>
[AttributeUsage(AttributeTargets.Class, AllowMultiple = false, Inherited = true)]
public sealed class MatryoshkaEncryptionAttribute : Attribute
{
    /// <summary>نوع التشفير المطلوب لهذا الكيان</summary>
    public MatryoshkaEncryptionType EncryptionType { get; }

    /// <summary>تشفير اسم الجدول (null = استخدام الإعداد العام)</summary>
    public bool? EncryptTableName { get; set; }

    /// <summary>تشفير أسماء الأعمدة (null = استخدام الإعداد العام)</summary>
    public bool? EncryptColumnNames { get; set; }

    public MatryoshkaEncryptionAttribute(MatryoshkaEncryptionType encryptionType)
    {
        EncryptionType = encryptionType;
    }
}

/// <summary>
/// تحديد نوع تشفير مخصص لحقل محدد.
/// <example>
/// <code>
/// public class User
/// {
///     public int Id { get; set; }
///     
///     [MatryoshkaPropertyEncryption(MatryoshkaEncryptionType.Hybrid)]
///     public string SocialSecurityNumber { get; set; }
///     
///     public string Name { get; set; } // يستخدم الإعداد الافتراضي
/// }
/// </code>
/// </example>
/// </summary>
[AttributeUsage(AttributeTargets.Property, AllowMultiple = false, Inherited = true)]
public sealed class MatryoshkaPropertyEncryptionAttribute : Attribute
{
    /// <summary>نوع التشفير المطلوب لهذا الحقل</summary>
    public MatryoshkaEncryptionType EncryptionType { get; }

    public MatryoshkaPropertyEncryptionAttribute(MatryoshkaEncryptionType encryptionType)
    {
        EncryptionType = encryptionType;
    }
}
