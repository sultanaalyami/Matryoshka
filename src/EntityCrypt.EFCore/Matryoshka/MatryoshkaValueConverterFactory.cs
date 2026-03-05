using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace EntityCrypt.EFCore.Matryoshka;

/// <summary>
/// مصنع لإنشاء ValueConverter لكل نوع بيانات CLR.
/// يُستخدم في Convention لتشفير/فك تشفير القيم عبر EF Core نفسه
/// بدلاً من Interceptors — مما يتجنب InvalidCastException عند تعيين
/// قيمة string مشفرة على خاصية من نوع int/bool/DateTime.
/// </summary>
internal static class MatryoshkaValueConverterFactory
{
    /// <summary>
    /// إنشاء ValueConverter بتشفير عشوائي (الأكثر أماناً — للحقول غير المفهرسة).
    /// EF Core يتعامل مع القيم null تلقائياً (لا يستدعي المحول).
    /// </summary>
    internal static ValueConverter? Create(Type clrType, string masterKey, MatryoshkaEncryptionType encType, byte[]? pqcSharedSecret = null)
    {
        return CreateInternal(clrType, masterKey, encType, deterministic: false, pqcSharedSecret);
    }

    /// <summary>
    /// إنشاء ValueConverter بتشفير حتمي (للحقول المفهرسة — يحافظ على عمل الفهارس والاستعلامات).
    /// نفس المدخل + نفس المفتاح = نفس النتيجة دائماً.
    /// </summary>
    internal static ValueConverter? CreateDeterministic(Type clrType, string masterKey, MatryoshkaEncryptionType encType, byte[]? pqcSharedSecret = null)
    {
        return CreateInternal(clrType, masterKey, encType, deterministic: true, pqcSharedSecret);
    }

    private static ValueConverter? CreateInternal(Type clrType, string masterKey, MatryoshkaEncryptionType encType, bool deterministic, byte[]? pqcSharedSecret = null)
    {
        var underlying = Nullable.GetUnderlyingType(clrType) ?? clrType;

        // دالة تشفير موحدة: عشوائي أو حتمي
        Func<string, string> encrypt = deterministic
            ? v => MatryoshkaValueCryptor.EncryptDeterministic(v, masterKey, encType, pqcSharedSecret)
            : v => MatryoshkaValueCryptor.Encrypt(v, masterKey, encType, pqcSharedSecret);

        if (underlying == typeof(string))
            return new ValueConverter<string, string>(
                v => encrypt(v),
                v => SafeDecrypt(v, masterKey, pqcSharedSecret));

        if (underlying == typeof(int))
            return new ValueConverter<int, string>(
                v => encrypt(v.ToString()),
                v => int.Parse(SafeDecrypt(v, masterKey, pqcSharedSecret)));

        if (underlying == typeof(long))
            return new ValueConverter<long, string>(
                v => encrypt(v.ToString()),
                v => long.Parse(SafeDecrypt(v, masterKey, pqcSharedSecret)));

        if (underlying == typeof(bool))
            return new ValueConverter<bool, string>(
                v => encrypt(v.ToString()),
                v => bool.Parse(SafeDecrypt(v, masterKey, pqcSharedSecret)));

        if (underlying == typeof(decimal))
            return new ValueConverter<decimal, string>(
                v => encrypt(v.ToString("G")),
                v => decimal.Parse(SafeDecrypt(v, masterKey, pqcSharedSecret)));

        if (underlying == typeof(double))
            return new ValueConverter<double, string>(
                v => encrypt(v.ToString("R")),
                v => double.Parse(SafeDecrypt(v, masterKey, pqcSharedSecret)));

        if (underlying == typeof(float))
            return new ValueConverter<float, string>(
                v => encrypt(v.ToString("R")),
                v => float.Parse(SafeDecrypt(v, masterKey, pqcSharedSecret)));

        if (underlying == typeof(DateTime))
            return new ValueConverter<DateTime, string>(
                v => encrypt(v.ToString("O")),
                v => DateTime.Parse(SafeDecrypt(v, masterKey, pqcSharedSecret)));

        if (underlying == typeof(DateTimeOffset))
            return new ValueConverter<DateTimeOffset, string>(
                v => encrypt(v.ToString("O")),
                v => DateTimeOffset.Parse(SafeDecrypt(v, masterKey, pqcSharedSecret)));

        if (underlying == typeof(DateOnly))
            return new ValueConverter<DateOnly, string>(
                v => encrypt(v.ToString("O")),
                v => DateOnly.Parse(SafeDecrypt(v, masterKey, pqcSharedSecret)));

        if (underlying == typeof(TimeOnly))
            return new ValueConverter<TimeOnly, string>(
                v => encrypt(v.ToString("O")),
                v => TimeOnly.Parse(SafeDecrypt(v, masterKey, pqcSharedSecret)));

        if (underlying == typeof(Guid))
            return new ValueConverter<Guid, string>(
                v => encrypt(v.ToString("N")),
                v => Guid.Parse(SafeDecrypt(v, masterKey, pqcSharedSecret)));

        if (underlying == typeof(short))
            return new ValueConverter<short, string>(
                v => encrypt(v.ToString()),
                v => short.Parse(SafeDecrypt(v, masterKey, pqcSharedSecret)));

        if (underlying == typeof(byte))
            return new ValueConverter<byte, string>(
                v => encrypt(v.ToString()),
                v => byte.Parse(SafeDecrypt(v, masterKey, pqcSharedSecret)));

        return null;
    }

    /// <summary>
    /// فك تشفير آمن — يدعم البيانات القديمة غير المشفرة (legacy data)
    /// </summary>
    private static string SafeDecrypt(string value, string masterKey, byte[]? pqcSharedSecret = null)
    {
        if (string.IsNullOrEmpty(value))
            return value;
        if (MatryoshkaValueCryptor.IsEncryptedValue(value))
            return MatryoshkaValueCryptor.Decrypt(value, masterKey, pqcSharedSecret);
        return value;
    }
}
