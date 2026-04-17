using System.Reflection;

namespace EntityCrypt.EFCore.Matryoshka;

/// <summary>
/// إعدادات Matryoshka للتشفير الشفاف لقواعد البيانات.
/// يتم بناؤها عبر <see cref="MatryoshkaOptionsBuilder"/>.
/// </summary>
public sealed class MatryoshkaOptions
{
    /// <summary>المفتاح الرئيسي للتشفير</summary>
    public string MasterKey { get; internal set; } = string.Empty;

    /// <summary>نوع التشفير الافتراضي لجميع الكيانات</summary>
    public MatryoshkaEncryptionType DefaultEncryptionType { get; internal set; } = MatryoshkaEncryptionType.AES256;

    /// <summary>تشفير أسماء الجداول</summary>
    public bool EncryptTableNames { get; internal set; } = true;

    /// <summary>تشفير أسماء الأعمدة</summary>
    public bool EncryptColumnNames { get; internal set; } = true;

    /// <summary>تشفير قيم الحقول</summary>
    public bool EncryptValues { get; internal set; } = true;

    /// <summary>
    /// الحفاظ على قيم PK/FK بدون تشفير (لضمان عمل العلاقات في قاعدة البيانات).
    /// أسماء أعمدة PK/FK تُشفَّر دائماً بغض النظر عن هذا الإعداد — لمنع تسريب بنية المخطط.
    /// </summary>
    public bool PreserveRelationships { get; internal set; } = true;

    /// <summary>تشفير المفاتيح الأساسية (PK)</summary>
    public bool EncryptPrimaryKeys { get; internal set; } = false;

    /// <summary>عرض تحذيرات الهجرة عند بدء التطبيق</summary>
    public bool ShowMigrationWarnings { get; internal set; } = true;

    /// <summary>الكيانات المستثناة من التشفير بالكامل</summary>
    public HashSet<Type> ExcludedEntities { get; } = new();

    /// <summary>الحقول المستثناة (EntityType.PropertyName)</summary>
    public HashSet<string> ExcludedProperties { get; } = new();

    /// <summary>إعدادات تشفير مخصصة لكيانات محددة</summary>
    public Dictionary<Type, MatryoshkaEncryptionType> EntityEncryptionOverrides { get; } = new();

    /// <summary>
    /// المفتاح المشترك المُشتق من ML-KEM (مطلوب لـ Hybrid و PostQuantum).
    /// يُملأ تلقائياً عند استدعاء WithPqcSession().
    /// </summary>
    public byte[]? PqcSharedSecret { get; internal set; }

    /// <summary>
    /// محلل أنواع الأعمدة — يُكتشف تلقائياً من مزود قاعدة البيانات.
    /// يضمن توافق Matryoshka مع SQL Server, SQLite, PostgreSQL, MySQL, إلخ.
    /// </summary>
    internal MatryoshkaColumnTypeResolver ColumnTypeResolver { get; set; } = MatryoshkaColumnTypeResolver.FromProvider(null);

    /// <summary>
    /// اشتقاق اسم قاعدة البيانات من المفتاح تلقائياً (مفعّل دائماً).
    /// كل مفتاح يُنتج قاعدة بيانات مستقلة — تغيير المفتاح = قاعدة جديدة.
    /// لا يتم تعديل أي ملف إعدادات (كل شيء في الذاكرة).
    /// </summary>
    internal bool UseKeyDerivedDatabase { get; set; } = true;

    /// <summary>
    /// تحويل نوع التشفير الخارجي للنوع الداخلي
    /// </summary>
    internal EncryptionLevel ToEncryptionLevel() => DefaultEncryptionType switch
    {
        MatryoshkaEncryptionType.AES256 => EncryptionLevel.Classical,
        MatryoshkaEncryptionType.Hybrid => EncryptionLevel.Hybrid,
        MatryoshkaEncryptionType.PostQuantum => EncryptionLevel.PostQuantum,
        _ => EncryptionLevel.Classical
    };

    internal EncryptionLevel ToEncryptionLevel(MatryoshkaEncryptionType type) => type switch
    {
        MatryoshkaEncryptionType.AES256 => EncryptionLevel.Classical,
        MatryoshkaEncryptionType.Hybrid => EncryptionLevel.Hybrid,
        MatryoshkaEncryptionType.PostQuantum => EncryptionLevel.PostQuantum,
        _ => EncryptionLevel.Classical
    };
}

/// <summary>
/// بنّاء إعدادات Matryoshka بأسلوب Fluent API.
/// <example>
/// <code>
/// options.UseMatryoshka("my-key", m => m
///     .WithEncryptionType(MatryoshkaEncryptionType.AES256)
///     .EncryptTableNames()
///     .EncryptColumnNames()
///     .PreserveRelationships()
///     .Exclude&lt;AuditLog&gt;()
/// );
/// </code>
/// </example>
/// </summary>
public sealed class MatryoshkaOptionsBuilder
{
    private readonly MatryoshkaOptions _options = new();

    internal MatryoshkaOptionsBuilder(string masterKey)
    {
        if (string.IsNullOrWhiteSpace(masterKey))
            throw new ArgumentException("Master key cannot be null or empty.", nameof(masterKey));

        _options.MasterKey = masterKey;
    }

    /// <summary>تحديد نوع التشفير الافتراضي</summary>
    public MatryoshkaOptionsBuilder WithEncryptionType(MatryoshkaEncryptionType type)
    {
        _options.DefaultEncryptionType = type;
        return this;
    }

    /// <summary>تفعيل/تعطيل تشفير أسماء الجداول (مفعّل افتراضياً)</summary>
    public MatryoshkaOptionsBuilder EncryptTableNames(bool encrypt = true)
    {
        _options.EncryptTableNames = encrypt;
        return this;
    }

    /// <summary>تفعيل/تعطيل تشفير أسماء الأعمدة (مفعّل افتراضياً)</summary>
    public MatryoshkaOptionsBuilder EncryptColumnNames(bool encrypt = true)
    {
        _options.EncryptColumnNames = encrypt;
        return this;
    }

    /// <summary>تفعيل/تعطيل تشفير القيم (مفعّل افتراضياً)</summary>
    public MatryoshkaOptionsBuilder EncryptValues(bool encrypt = true)
    {
        _options.EncryptValues = encrypt;
        return this;
    }

    /// <summary>
    /// الحفاظ على قيم PK/FK بدون تشفير (مفعّل افتراضياً).
    /// أسماء الأعمدة تُشفَّر دائماً لمنع تسريب بنية المخطط.
    /// </summary>
    public MatryoshkaOptionsBuilder PreserveRelationships(bool preserve = true)
    {
        _options.PreserveRelationships = preserve;
        return this;
    }

    /// <summary>تشفير المفاتيح الأساسية (معطّل افتراضياً)</summary>
    public MatryoshkaOptionsBuilder EncryptPrimaryKeys(bool encrypt = true)
    {
        _options.EncryptPrimaryKeys = encrypt;
        return this;
    }

    /// <summary>عرض تحذيرات الهجرة عند بدء التطبيق</summary>
    public MatryoshkaOptionsBuilder ShowMigrationWarnings(bool show = true)
    {
        _options.ShowMigrationWarnings = show;
        return this;
    }

    /// <summary>استثناء كيان من التشفير بالكامل</summary>
    public MatryoshkaOptionsBuilder Exclude<TEntity>() where TEntity : class
    {
        _options.ExcludedEntities.Add(typeof(TEntity));
        return this;
    }

    /// <summary>استثناء حقل محدد من التشفير</summary>
    public MatryoshkaOptionsBuilder ExcludeProperty<TEntity>(string propertyName) where TEntity : class
    {
        _options.ExcludedProperties.Add($"{typeof(TEntity).FullName}.{propertyName}");
        return this;
    }

    /// <summary>تحديد نوع تشفير مخصص لكيان محدد</summary>
    public MatryoshkaOptionsBuilder WithEntityEncryption<TEntity>(MatryoshkaEncryptionType type) where TEntity : class
    {
        _options.EntityEncryptionOverrides[typeof(TEntity)] = type;
        return this;
    }

    // UseKeyDerivedDatabase مفعّل دائماً — لا حاجة لتفعيله يدوياً

    /// <summary>
    /// توفير جلسة ML-KEM للتشفير الهجين/ما بعد الكم.
    /// مطلوب عند استخدام <see cref="MatryoshkaEncryptionType.Hybrid"/> أو <see cref="MatryoshkaEncryptionType.PostQuantum"/>.
    /// <example>
    /// <code>
    /// // توليد مرة واحدة:
    /// var keys = MatryoshkaPqc.GenerateKeys();
    /// var session = MatryoshkaPqc.CreateSession(keys.PublicKey);
    /// // احفظ keys.PrivateKey و session.KemCiphertext بأمان
    /// 
    /// // استخدام كل مرة:
    /// .WithPqcSession(privateKey, kemCiphertext)
    /// </code>
    /// </example>
    /// </summary>
    public MatryoshkaOptionsBuilder WithPqcSession(byte[] privateKey, byte[] kemCiphertext)
    {
        _options.PqcSharedSecret = MatryoshkaPqc.RecoverSharedSecret(privateKey, kemCiphertext);
        return this;
    }

    /// <summary>
    /// توفير المفتاح المشترك مباشرة (إذا كان متاحاً بالفعل).
    /// </summary>
    public MatryoshkaOptionsBuilder WithPqcSharedSecret(byte[] sharedSecret)
    {
        _options.PqcSharedSecret = sharedSecret;
        return this;
    }

    internal MatryoshkaOptions Build()
    {
        // التحقق: Hybrid/PostQuantum يتطلب مفاتيح PQC
        if (_options.DefaultEncryptionType is MatryoshkaEncryptionType.Hybrid
                or MatryoshkaEncryptionType.PostQuantum
            && _options.PqcSharedSecret == null)
        {
            throw new InvalidOperationException(
                $"Matryoshka: Encryption type '{_options.DefaultEncryptionType}' requires PQC keys. " +
                "Call .WithPqcSession(privateKey, kemCiphertext) or use MatryoshkaPqc.GenerateKeys() first.");
        }

        return _options;
    }
}
