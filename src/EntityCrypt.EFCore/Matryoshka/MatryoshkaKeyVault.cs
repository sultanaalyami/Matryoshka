using System.Data.Common;
using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;

namespace EntityCrypt.EFCore.Matryoshka;

/// <summary>
/// يدير ربط المفتاح بقاعدة البيانات بشكل حتمي وآمن.
/// 
/// <para><b>المبدأ:</b> اسم قاعدة البيانات مُشتق من المفتاح نفسه — لا حاجة لتخزينه.</para>
/// 
/// <para><b>عند تغيير المفتاح:</b></para>
/// <list type="number">
///   <item>المفتاح الجديد يُنتج اسم قاعدة بيانات جديد</item>
///   <item>EF Core تُنشئ قاعدة البيانات الجديدة تلقائياً عبر <c>EnsureCreated</c> أو الهجرات</item>
///   <item>البيانات القديمة تبقى آمنة في قاعدة البيانات القديمة</item>
///   <item>لا يتم تعديل أي ملف إعدادات أو متغير بيئة</item>
/// </list>
/// 
/// <para><b>لماذا هذا آمن:</b></para>
/// <list type="bullet">
///   <item>الهندسة العكسية لاسم القاعدة لا تكشف المفتاح (HMAC أحادي الاتجاه)</item>
///   <item>لا وجود لملف يربط المفتاح بقاعدة البيانات (كل شيء في الذاكرة)</item>
///   <item>المفتاح الخاطئ ينتج قاعدة بيانات غير موجودة = فشل فوري بدلاً من بيانات تالفة</item>
/// </list>
/// </summary>
public static class MatryoshkaKeyVault
{
    private const string DbPrefix = "matryoshka_";
    private const string HmacContext = "matryoshka:db-name-derivation:v1";
    private const string FingerprintContext = "matryoshka:key-fingerprint:v1";
    private const string KeyProofTable = "__MatryoshkaKeyProof";

    /// <summary>
    /// اشتقاق لاحقة اسم قاعدة البيانات من المفتاح (8 حروف hex حتمية).
    /// نفس المفتاح → نفس الاسم دائماً. مفتاح مختلف → اسم مختلف.
    /// </summary>
    public static string DeriveDbSuffix(string masterKey)
    {
        var keyBytes = Encoding.UTF8.GetBytes(masterKey);
        var contextBytes = Encoding.UTF8.GetBytes(HmacContext);
        var hash = HMACSHA256.HashData(keyBytes, contextBytes);
        return Convert.ToHexString(hash, 0, 4).ToLowerInvariant(); // 8 hex chars
    }

    /// <summary>
    /// اشتقاق اسم قاعدة البيانات الكامل: <c>matryoshka_{8hex}</c>
    /// </summary>
    public static string DeriveDbName(string masterKey)
    {
        return $"{DbPrefix}{DeriveDbSuffix(masterKey)}";
    }

    /// <summary>
    /// اشتقاق بصمة المفتاح — HMAC بسياق مختلف عن اشتقاق اسم القاعدة.
    /// تُخزّن في جدول <c>__MatryoshkaKeyProof</c> لإثبات ملكية المفتاح.
    /// 
    /// <para><b>لماذا سياق مختلف؟</b></para>
    /// <list type="bullet">
    ///   <item>معرفة اسم القاعدة لا تكفي لتخمين البصمة (أحادي الاتجاه)</item>
    ///   <item>البصمة تُثبت أن المفتاح المُدخل هو <b>نفسه</b> الذي أنشأ القاعدة</item>
    ///   <item>مفتاح عشوائي ← بصمة مختلفة ← رفض فوري بدلاً من false positive</item>
    /// </list>
    /// </summary>
    public static string DeriveKeyFingerprint(string masterKey)
    {
        var keyBytes = Encoding.UTF8.GetBytes(masterKey);
        var contextBytes = Encoding.UTF8.GetBytes(FingerprintContext);
        var hash = HMACSHA256.HashData(keyBytes, contextBytes);
        return Convert.ToHexString(hash).ToLowerInvariant(); // 64 hex chars = 256-bit
    }

    /// <summary>
    /// إنشاء جدول إثبات المفتاح وختمه — يُستدعى مرة واحدة بعد تطبيق الهجرات.
    /// يُخزّن بصمة المفتاح الحالي لإثبات الملكية لاحقاً.
    /// يعمل مع SQL Server و SQLite و PostgreSQL.
    /// </summary>
    public static async Task StampKeyProofAsync(DbConnection connection, string masterKey)
    {
        var fingerprint = DeriveKeyFingerprint(masterKey);
        var dbName = DeriveDbName(masterKey);

        if (connection.State != System.Data.ConnectionState.Open)
            await connection.OpenAsync();

        var isSqlite = connection.GetType().Name.Contains("Sqlite", StringComparison.OrdinalIgnoreCase);
        var isNpgsql = connection.GetType().Name.Contains("Npgsql", StringComparison.OrdinalIgnoreCase);

        // إنشاء الجدول إن لم يكن موجوداً — بصياغة متوافقة مع كل مزود
        using (var cmd = connection.CreateCommand())
        {
            if (isSqlite)
            {
                cmd.CommandText = $"""
                    CREATE TABLE IF NOT EXISTS [{KeyProofTable}] (
                        Id INTEGER PRIMARY KEY CHECK (Id = 1),
                        KeyFingerprint TEXT NOT NULL,
                        DatabaseName TEXT NOT NULL,
                        CreatedUtc TEXT NOT NULL DEFAULT (datetime('now')),
                        SchemaVersion INTEGER NOT NULL DEFAULT 1
                    );
                    """;
            }
            else if (isNpgsql)
            {
                cmd.CommandText = $"""
                    CREATE TABLE IF NOT EXISTS "{KeyProofTable}" (
                        "Id" INT PRIMARY KEY DEFAULT 1 CHECK ("Id" = 1),
                        "KeyFingerprint" VARCHAR(128) NOT NULL,
                        "DatabaseName" VARCHAR(128) NOT NULL,
                        "CreatedUtc" TIMESTAMPTZ NOT NULL DEFAULT NOW(),
                        "SchemaVersion" INT NOT NULL DEFAULT 1
                    );
                    """;
            }
            else
            {
                // SQL Server
                cmd.CommandText = $"""
                    IF NOT EXISTS (SELECT 1 FROM sys.tables WHERE name = '{KeyProofTable}')
                    CREATE TABLE [{KeyProofTable}] (
                        Id INT PRIMARY KEY DEFAULT 1,
                        KeyFingerprint NVARCHAR(128) NOT NULL,
                        DatabaseName NVARCHAR(128) NOT NULL,
                        CreatedUtc DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(),
                        SchemaVersion INT NOT NULL DEFAULT 1,
                        CONSTRAINT CK_{KeyProofTable}_SingleRow CHECK (Id = 1)
                    );
                    """;
            }
            await cmd.ExecuteNonQueryAsync();
        }

        // إدراج أو تحديث البصمة (صف واحد فقط)
        using (var cmd = connection.CreateCommand())
        {
            if (isSqlite)
            {
                cmd.CommandText = $"""
                    INSERT INTO [{KeyProofTable}] (Id, KeyFingerprint, DatabaseName)
                    VALUES (1, @fp, @db)
                    ON CONFLICT(Id) DO UPDATE SET KeyFingerprint = @fp, DatabaseName = @db;
                    """;
            }
            else if (isNpgsql)
            {
                cmd.CommandText = $"""
                    INSERT INTO "{KeyProofTable}" ("Id", "KeyFingerprint", "DatabaseName")
                    VALUES (1, @fp, @db)
                    ON CONFLICT ("Id") DO UPDATE SET "KeyFingerprint" = @fp, "DatabaseName" = @db;
                    """;
            }
            else
            {
                // SQL Server — MERGE
                cmd.CommandText = $"""
                    MERGE [{KeyProofTable}] AS target
                    USING (SELECT 1 AS Id) AS source ON target.Id = source.Id
                    WHEN MATCHED THEN
                        UPDATE SET KeyFingerprint = @fp, DatabaseName = @db
                    WHEN NOT MATCHED THEN
                        INSERT (Id, KeyFingerprint, DatabaseName) VALUES (1, @fp, @db);
                    """;
            }

            var pFp = cmd.CreateParameter();
            pFp.ParameterName = "@fp";
            pFp.Value = fingerprint;
            cmd.Parameters.Add(pFp);

            var pDb = cmd.CreateParameter();
            pDb.ParameterName = "@db";
            pDb.Value = dbName;
            cmd.Parameters.Add(pDb);

            await cmd.ExecuteNonQueryAsync();
        }
    }

    /// <summary>
    /// التحقق التشفيري من المفتاح: يقارن البصمة المُشتقة مع البصمة المُخزّنة في القاعدة.
    /// 
    /// <returns>
    /// <see cref="KeyProofResult"/> مع حالة مفصّلة:
    /// <list type="bullet">
    ///   <item><b>Verified</b> — البصمة تتطابق ← المفتاح صحيح 100%</item>
    ///   <item><b>Mismatch</b> — بصمة مختلفة ← مفتاح خاطئ حتماً</item>
    ///   <item><b>NoProofTable</b> — لا يوجد جدول إثبات ← قاعدة قديمة بدون بصمة</item>
    ///   <item><b>DatabaseNotFound</b> — القاعدة غير موجودة</item>
    /// </list>
    /// </returns>
    /// </summary>
    public static async Task<KeyProofResult> VerifyKeyProofAsync(DbConnection connection, string candidateKey)
    {
        var expectedFingerprint = DeriveKeyFingerprint(candidateKey);

        try
        {
            if (connection.State != System.Data.ConnectionState.Open)
                await connection.OpenAsync();
        }
        catch
        {
            return new KeyProofResult(KeyProofStatus.DatabaseNotFound, expectedFingerprint, null);
        }

        // هل جدول الإثبات موجود؟
        string? storedFingerprint;
        try
        {
            using var cmd = connection.CreateCommand();
            cmd.CommandText = $"SELECT KeyFingerprint FROM [{KeyProofTable}] WHERE Id = 1";
            var result = await cmd.ExecuteScalarAsync();
            storedFingerprint = result as string;
        }
        catch
        {
            // الجدول غير موجود — قاعدة بيانات قديمة بدون إثبات
            return new KeyProofResult(KeyProofStatus.NoProofTable, expectedFingerprint, null);
        }

        if (string.IsNullOrEmpty(storedFingerprint))
            return new KeyProofResult(KeyProofStatus.NoProofTable, expectedFingerprint, null);

        // مقارنة ثابتة الوقت لمنع timing attacks
        var match = CryptographicOperations.FixedTimeEquals(
            Encoding.UTF8.GetBytes(expectedFingerprint),
            Encoding.UTF8.GetBytes(storedFingerprint));

        return match
            ? new KeyProofResult(KeyProofStatus.Verified, expectedFingerprint, storedFingerprint)
            : new KeyProofResult(KeyProofStatus.Mismatch, expectedFingerprint, storedFingerprint);
    }

    /// <summary>
    /// تعديل connection string لاستخدام اسم قاعدة البيانات المُشتق من المفتاح.
    /// يستبدل <c>Database=...</c> أو <c>Initial Catalog=...</c> تلقائياً.
    /// </summary>
    /// <param name="connectionString">connection string الأصلي</param>
    /// <param name="masterKey">المفتاح الرئيسي</param>
    /// <returns>connection string معدّل باسم القاعدة المُشتق</returns>
    public static string ApplyDerivedDbName(string connectionString, string masterKey)
    {
        var dbName = DeriveDbName(masterKey);
        var builder = new DbConnectionStringBuilder { ConnectionString = connectionString };

        // SQL Server: "Database" أو "Initial Catalog"
        if (builder.ContainsKey("Database"))
            builder["Database"] = dbName;
        else if (builder.ContainsKey("Initial Catalog"))
            builder["Initial Catalog"] = dbName;
        // SQLite: "Data Source"
        else if (builder.ContainsKey("Data Source"))
        {
            var original = builder["Data Source"]?.ToString() ?? "";
            // إذا كان مسار ملف، نحتفظ بالمجلد ونغيّر اسم الملف
            if (original.EndsWith(".db", StringComparison.OrdinalIgnoreCase))
            {
                var dir = Path.GetDirectoryName(original);
                builder["Data Source"] = string.IsNullOrEmpty(dir)
                    ? $"{dbName}.db"
                    : Path.Combine(dir, $"{dbName}.db");
            }
            else
            {
                builder["Data Source"] = $"{dbName}.db";
            }
        }
        else
        {
            // fallback: إضافة Database
            builder["Database"] = dbName;
        }

        return builder.ConnectionString;
    }

    /// <summary>
    /// التحقق من صحة المفتاح بمحاولة الاتصال بقاعدة البيانات المُشتقة.
    /// إذا لم تكن القاعدة موجودة، يعني أن المفتاح جديد أو خاطئ.
    /// </summary>
    public static async Task<KeyValidationResult> ValidateKeyAsync(
        DbContext context,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var canConnect = await context.Database.CanConnectAsync(cancellationToken);
            if (!canConnect)
                return KeyValidationResult.NewKey;

            // القاعدة موجودة — نتحقق أن المخطط يحتوي جداول Matryoshka
            var hasTables = await HasMatryoshkaTablesAsync(context, cancellationToken);
            return hasTables
                ? KeyValidationResult.Valid
                : KeyValidationResult.NewKey;
        }
        catch
        {
            return KeyValidationResult.NewKey;
        }
    }

    private static async Task<bool> HasMatryoshkaTablesAsync(
        DbContext context,
        CancellationToken cancellationToken)
    {
        try
        {
            var connection = context.Database.GetDbConnection();
            if (connection.State != System.Data.ConnectionState.Open)
                await connection.OpenAsync(cancellationToken);

            using var cmd = connection.CreateCommand();
            cmd.CommandText = connection.GetType().Name.Contains("Sqlite", StringComparison.OrdinalIgnoreCase)
                ? "SELECT COUNT(*) FROM sqlite_master WHERE type='table' AND name LIKE 'mt_%'"
                : "SELECT COUNT(*) FROM INFORMATION_SCHEMA.TABLES WHERE TABLE_NAME LIKE 'mt_%'";

            var result = await cmd.ExecuteScalarAsync(cancellationToken);
            return result != null && Convert.ToInt32(result) > 0;
        }
        catch
        {
            return false;
        }
    }
}

/// <summary>نتيجة التحقق من المفتاح</summary>
public enum KeyValidationResult
{
    /// <summary>المفتاح صحيح — القاعدة موجودة والمخطط متوافق</summary>
    Valid,
    /// <summary>مفتاح جديد — لا توجد قاعدة بيانات مطابقة (ستُنشأ تلقائياً)</summary>
    NewKey
}

/// <summary>حالة التحقق التشفيري من المفتاح</summary>
public enum KeyProofStatus
{
    /// <summary>البصمة تتطابق — المفتاح مؤكد تشفيرياً ✅</summary>
    Verified,
    /// <summary>البصمة لا تتطابق — المفتاح خاطئ حتماً ❌</summary>
    Mismatch,
    /// <summary>لا يوجد جدول إثبات — قاعدة بيانات قديمة ⚠️</summary>
    NoProofTable,
    /// <summary>القاعدة غير موجودة على الخادم</summary>
    DatabaseNotFound
}

/// <summary>نتيجة التحقق التشفيري مع التفاصيل</summary>
public sealed record KeyProofResult(
    KeyProofStatus Status,
    string ExpectedFingerprint,
    string? StoredFingerprint)
{
    public bool IsVerified => Status == KeyProofStatus.Verified;
}
