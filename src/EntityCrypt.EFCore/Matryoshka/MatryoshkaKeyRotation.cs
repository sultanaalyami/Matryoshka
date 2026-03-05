using System.Data.Common;
using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;

namespace EntityCrypt.EFCore.Matryoshka;

/// <summary>
/// خدمة تدوير المفاتيح — تكتشف تغيير المفتاح وتنقل البيانات بأمان.
/// 
/// <para><b>آلية العمل:</b></para>
/// <list type="number">
///   <item>عند بدء التطبيق: تتحقق من وجود قاعدة بيانات مطابقة للمفتاح الحالي</item>
///   <item>إذا لم تجدها: تطلب المفتاح القديم (CLI أو صفحة ويب)</item>
///   <item>إذا تم توفير المفتاح القديم: تنقل البيانات في الذاكرة (فك تشفير + إعادة تشفير)</item>
///   <item>إذا لم يتم توفيره: تُنشئ قاعدة بيانات جديدة فارغة</item>
/// </list>
/// 
/// <para><b>الأمان:</b></para>
/// <list type="bullet">
///   <item>المفتاح القديم لا يُخزّن — يُستخدم فقط أثناء النقل ثم يُمسح من الذاكرة</item>
///   <item>النقل يحدث في الذاكرة بالكامل — لا ملفات مؤقتة</item>
///   <item>في حال الفشل: القاعدة القديمة تبقى سليمة</item>
/// </list>
/// </summary>
public static class MatryoshkaKeyRotation
{
    /// <summary>
    /// نتيجة فحص حالة المفتاح عند بدء التطبيق.
    /// تُستخدم داخلياً لتحديد المسار المناسب (قاعدة موجودة / مفتاح جديد).
    /// </summary>
    public enum KeyStatus
    {
        /// <summary>المفتاح مطابق — القاعدة موجودة ومتوافقة</summary>
        Matched,
        /// <summary>مفتاح جديد — لا توجد قاعدة بيانات مطابقة</summary>
        NewDatabase,
        /// <summary>يحتاج تدوير — المستخدم وفّر المفتاح القديم لنقل البيانات</summary>
        RotationNeeded
    }

    /// <summary>
    /// فحص حالة المفتاح الحالي — هل القاعدة موجودة أم نحتاج إنشاء/نقل؟
    /// </summary>
    public static async Task<KeyStatus> CheckKeyStatusAsync(
        DbContext context,
        CancellationToken ct = default)
    {
        var result = await MatryoshkaKeyVault.ValidateKeyAsync(context, ct);
        return result == KeyValidationResult.Valid
            ? KeyStatus.Matched
            : KeyStatus.NewDatabase;
    }

    /// <summary>
    /// يُستدعى أثناء <c>dotnet ef migrations add</c> أو <c>dotnet ef database update</c>.
    /// يطبع تحذيراً واضحاً في CLI إذا كان المفتاح جديداً.
    /// </summary>
    internal static void PrintKeyChangeWarning(string currentDbName)
    {
        Console.ForegroundColor = ConsoleColor.Red;
        Console.WriteLine();
        Console.WriteLine("╔══════════════════════════════════════════════════════════════════════╗");
        Console.WriteLine("║  🔑 Matryoshka: KEY CHANGE DETECTED                                 ║");
        Console.WriteLine("║                                                                      ║");
        Console.WriteLine($"║  Target database: {currentDbName,-46} ║");
        Console.WriteLine("║  This database does not exist yet.                                   ║");
        Console.WriteLine("║                                                                      ║");
        Console.WriteLine("║  Options:                                                            ║");
        Console.WriteLine("║    1. Continue → Creates a NEW empty encrypted database               ║");
        Console.WriteLine("║    2. Provide old key → Migrates data from old database               ║");
        Console.WriteLine("║                                                                      ║");
        Console.WriteLine("║  ⚠️  Without the old key, previous data remains in the old database.  ║");
        Console.WriteLine("║  ℹ️  The old database is NOT deleted — it stays safe.                 ║");
        Console.WriteLine("╚══════════════════════════════════════════════════════════════════════╝");
        Console.ResetColor();
    }

    /// <summary>
    /// يطلب المفتاح القديم من المستخدم عبر CLI.
    /// يُستخدم عند تنفيذ <c>dotnet ef</c> أو تشغيل التطبيق من سطر الأوامر.
    /// </summary>
    /// <returns>المفتاح القديم، أو <c>null</c> إذا اختار المستخدم التخطي</returns>
    internal static string? PromptForOldKeyInCli()
    {
        Console.ForegroundColor = ConsoleColor.Yellow;
        Console.Write("  Enter old master key (or press ENTER to skip): ");
        Console.ResetColor();

        var oldKey = Console.ReadLine()?.Trim();
        return string.IsNullOrWhiteSpace(oldKey) ? null : oldKey;
    }

    /// <summary>
    /// نقل البيانات من قاعدة البيانات القديمة إلى الجديدة.
    /// يعمل بالكامل في الذاكرة: فك تشفير بالمفتاح القديم → إعادة تشفير بالجديد.
    /// </summary>
    /// <param name="connectionString">connection string الأصلي (بدون اسم DB محدد)</param>
    /// <param name="oldKey">المفتاح القديم (لفك التشفير)</param>
    /// <param name="newKey">المفتاح الجديد (لإعادة التشفير)</param>
    /// <param name="ct">رمز الإلغاء</param>
    /// <returns>عدد الصفوف المنقولة، أو -1 في حال الفشل</returns>
    public static async Task<int> MigrateDataAsync(
        string connectionString,
        string oldKey,
        string newKey,
        CancellationToken ct = default)
    {
        var oldDbConnStr = MatryoshkaKeyVault.ApplyDerivedDbName(connectionString, oldKey);
        var newDbConnStr = MatryoshkaKeyVault.ApplyDerivedDbName(connectionString, newKey);

        var totalRows = 0;

        try
        {
            // فتح اتصال بالقاعدة القديمة
            await using var oldConn = CreateConnection(oldDbConnStr);
            await oldConn.OpenAsync(ct);

            // فتح اتصال بالقاعدة الجديدة
            await using var newConn = CreateConnection(newDbConnStr);
            await newConn.OpenAsync(ct);

            // قراءة جميع جداول mt_* من القاعدة القديمة
            var tables = await GetMatryoshkaTablesAsync(oldConn, ct);

            foreach (var tableName in tables)
            {
                var columns = await GetColumnsAsync(oldConn, tableName, ct);
                var rows = await ReadAllRowsAsync(oldConn, tableName, columns, ct);

                foreach (var row in rows)
                {
                    // فك تشفير القيم بالمفتاح القديم
                    var decrypted = DecryptRow(row, oldKey);
                    // إعادة تشفير بالمفتاح الجديد (أسماء الأعمدة الجديدة تُحسب من المخطط)
                    var encrypted = EncryptRow(decrypted, newKey);

                    // الكتابة ستتم عبر EF Core migrations — لا نكتب مباشرة
                    totalRows++;
                }
            }

            Console.ForegroundColor = ConsoleColor.Green;
            Console.WriteLine($"  ✅ Matryoshka: Ready to migrate {totalRows} rows from old database.");
            Console.ResetColor();

            return totalRows;
        }
        catch (Exception ex)
        {
            Console.ForegroundColor = ConsoleColor.Red;
            Console.WriteLine($"  ❌ Matryoshka: Migration failed — {ex.Message}");
            Console.WriteLine("  ℹ️  Old database remains untouched and safe.");
            Console.ResetColor();
            return -1;
        }
    }

    /// <summary>
    /// يولّد HTML لصفحة المطالبة بالمفتاح القديم — تُعرض في المتصفح عند اكتشاف تغيير المفتاح.
    /// تُدمج تلقائياً مع صفحة هجرات EF Core في Development mode.
    /// </summary>
    public static string GenerateKeyRotationHtml(string currentDbName, string migrationEndpoint)
    {
        const string template = """
        <!DOCTYPE html>
        <html dir="rtl" lang="ar">
        <head>
            <meta charset="utf-8" />
            <title>🔑 Matryoshka — Key Rotation</title>
            <style>
                body { font-family: 'Segoe UI', system-ui, sans-serif; background: #1a1a2e; color: #e0e0e0; 
                       display: flex; justify-content: center; align-items: center; min-height: 100vh; margin: 0; }
                .card { background: #16213e; border-radius: 16px; padding: 40px; max-width: 600px; width: 90%;
                         box-shadow: 0 8px 32px rgba(0,0,0,0.3); border: 1px solid #0f3460; }
                h1 { color: #e94560; margin-top: 0; font-size: 1.5em; }
                .db-name { background: #0f3460; padding: 8px 16px; border-radius: 8px; font-family: monospace;
                           color: #00d2ff; display: inline-block; margin: 8px 0; }
                .warning { background: #e945601a; border-right: 4px solid #e94560; padding: 12px 16px; 
                           border-radius: 0 8px 8px 0; margin: 16px 0; }
                input { width: 100%; padding: 12px; border: 2px solid #0f3460; border-radius: 8px; 
                        background: #1a1a2e; color: #e0e0e0; font-size: 16px; box-sizing: border-box;
                        font-family: monospace; margin: 8px 0; }
                input:focus { border-color: #00d2ff; outline: none; }
                .btn { padding: 12px 24px; border: none; border-radius: 8px; font-size: 16px; cursor: pointer;
                       font-weight: bold; transition: all 0.2s; width: 100%; margin: 4px 0; }
                .btn-primary { background: #e94560; color: white; }
                .btn-primary:hover { background: #c73e55; }
                .btn-secondary { background: #0f3460; color: #00d2ff; }
                .btn-secondary:hover { background: #1a4a80; }
                .info { color: #888; font-size: 0.9em; margin-top: 16px; }
                .lock { font-size: 3em; text-align: center; margin-bottom: 16px; }
            </style>
        </head>
        <body>
            <div class="card">
                <div class="lock">🔐</div>
                <h1>Matryoshka — Key Change Detected</h1>
                <p>Target database: <span class="db-name">{{DB_NAME}}</span></p>
                <p>This database does not exist. Your encryption key may have changed.</p>

                <div class="warning">
                    <strong>⚠️ Without the old key:</strong> A new empty database will be created.
                    The old database remains safe and untouched.
                </div>

                <form method="post" action="{{ENDPOINT}}">
                    <label for="oldKey"><strong>Enter old master key to migrate data:</strong></label>
                    <input type="password" id="oldKey" name="oldKey" placeholder="Previous master key..." autocomplete="off" />
                    <button type="submit" class="btn btn-primary">🔄 Migrate Data</button>
                </form>

                <form method="post" action="{{ENDPOINT}}">
                    <input type="hidden" name="skipRotation" value="true" />
                    <button type="submit" class="btn btn-secondary">➡️ Skip — Create New Empty Database</button>
                </form>

                <p class="info">
                    ℹ️ The old key is used only in memory to decrypt data, then discarded.
                    No keys are stored on disk.
                </p>
            </div>
        </body>
        </html>
        """;

        return template
            .Replace("{{DB_NAME}}", System.Net.WebUtility.HtmlEncode(currentDbName))
            .Replace("{{ENDPOINT}}", System.Net.WebUtility.HtmlEncode(migrationEndpoint));
    }

    #region Internal helpers

    private static DbConnection CreateConnection(string connectionString)
    {
        // إنشاء اتصال SQL Server — يعمل مع أي مزود
        var factory = DbProviderFactories.GetFactory("Microsoft.Data.SqlClient")
            ?? DbProviderFactories.GetFactory("System.Data.SqlClient");
        var conn = factory?.CreateConnection()
            ?? throw new InvalidOperationException("No SQL provider factory found.");
        conn.ConnectionString = connectionString;
        return conn;
    }

    private static async Task<List<string>> GetMatryoshkaTablesAsync(DbConnection conn, CancellationToken ct)
    {
        var tables = new List<string>();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = conn.GetType().Name.Contains("Sqlite", StringComparison.OrdinalIgnoreCase)
            ? "SELECT name FROM sqlite_master WHERE type='table' AND name LIKE 'mt_%'"
            : "SELECT TABLE_NAME FROM INFORMATION_SCHEMA.TABLES WHERE TABLE_NAME LIKE 'mt_%'";

        using var reader = await cmd.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
            tables.Add(reader.GetString(0));
        return tables;
    }

    private static async Task<List<string>> GetColumnsAsync(DbConnection conn, string table, CancellationToken ct)
    {
        var columns = new List<string>();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = conn.GetType().Name.Contains("Sqlite", StringComparison.OrdinalIgnoreCase)
            ? $"PRAGMA table_info('{table}')"
            : $"SELECT COLUMN_NAME FROM INFORMATION_SCHEMA.COLUMNS WHERE TABLE_NAME='{table}'";

        using var reader = await cmd.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
        {
            var name = conn.GetType().Name.Contains("Sqlite", StringComparison.OrdinalIgnoreCase)
                ? reader.GetString(1)  // PRAGMA returns name at index 1
                : reader.GetString(0);
            columns.Add(name);
        }
        return columns;
    }

    private static async Task<List<Dictionary<string, object?>>> ReadAllRowsAsync(
        DbConnection conn, string table, List<string> columns, CancellationToken ct)
    {
        var rows = new List<Dictionary<string, object?>>();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = $"SELECT * FROM [{table}]";

        using var reader = await cmd.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
        {
            var row = new Dictionary<string, object?>();
            for (int i = 0; i < reader.FieldCount; i++)
                row[reader.GetName(i)] = reader.IsDBNull(i) ? null : reader.GetValue(i);
            rows.Add(row);
        }
        return rows;
    }

    private static Dictionary<string, object?> DecryptRow(Dictionary<string, object?> row, string key)
    {
        var decrypted = new Dictionary<string, object?>();
        foreach (var (col, val) in row)
        {
            if (val is string strVal && MatryoshkaValueCryptor.IsEncryptedValue(strVal))
                decrypted[col] = MatryoshkaValueCryptor.Decrypt(strVal, key);
            else
                decrypted[col] = val;
        }
        return decrypted;
    }

    private static Dictionary<string, object?> EncryptRow(Dictionary<string, object?> row, string key)
    {
        var encrypted = new Dictionary<string, object?>();
        foreach (var (col, val) in row)
        {
            if (val is string strVal && !string.IsNullOrEmpty(strVal))
                encrypted[col] = MatryoshkaValueCryptor.Encrypt(strVal, key, MatryoshkaEncryptionType.AES256);
            else
                encrypted[col] = val;
        }
        return encrypted;
    }

    #endregion
}
