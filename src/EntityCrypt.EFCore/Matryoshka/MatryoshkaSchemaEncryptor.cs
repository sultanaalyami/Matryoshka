using System.Security.Cryptography;
using System.Text;

namespace EntityCrypt.EFCore.Matryoshka;

/// <summary>
/// خدمة تشفير أسماء المخطط (جداول وأعمدة) بشكل حتمي (deterministic).
/// نفس الاسم + نفس المفتاح = نفس النتيجة دائماً (ضروري للهجرات).
/// </summary>
internal static class MatryoshkaSchemaEncryptor
{
    /// <summary>
    /// تشفير اسم جدول بشكل حتمي
    /// </summary>
    internal static string EncryptTableName(string tableName, string masterKey)
    {
        var hash = ComputeDeterministicHash(tableName, masterKey, "table");
        return $"mt_{hash}";
    }

    /// <summary>
    /// تشفير اسم عمود بشكل حتمي
    /// </summary>
    internal static string EncryptColumnName(string columnName, string tableName, string masterKey)
    {
        var hash = ComputeDeterministicHash($"{tableName}.{columnName}", masterKey, "column");
        return $"mc_{hash}";
    }

    /// <summary>
    /// حساب hash حتمي قصير (12 حرف hex) لاستخدامه كاسم
    /// </summary>
    private static string ComputeDeterministicHash(string input, string key, string context)
    {
        var keyBytes = Encoding.UTF8.GetBytes(key);
        var inputBytes = Encoding.UTF8.GetBytes($"matryoshka:{context}:{input}");
        var hmac = HMACSHA256.HashData(keyBytes, inputBytes);
        // 12 hex chars = 6 bytes = enough uniqueness, short enough for DB identifiers
        return Convert.ToHexString(hmac, 0, 6).ToLowerInvariant();
    }
}
