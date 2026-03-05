namespace EntityCrypt.EFCore.Matryoshka;

/// <summary>
/// أنواع التشفير المدعومة في Matryoshka
/// </summary>
public enum MatryoshkaEncryptionType
{
    /// <summary>تشفير AES-256 كلاسيكي (الافتراضي - سريع وآمن)</summary>
    AES256 = 0,

    /// <summary>تشفير هجين: AES-256 + ML-KEM (مقاوم للحوسبة الكمية)</summary>
    Hybrid = 1,

    /// <summary>تشفير ما بعد الكم فقط (ML-KEM)</summary>
    PostQuantum = 2
}
