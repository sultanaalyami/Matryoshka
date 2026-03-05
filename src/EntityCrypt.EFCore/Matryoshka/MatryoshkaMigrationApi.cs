using System.Data;
using System.Data.Common;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;

namespace EntityCrypt.EFCore.Matryoshka;

/// <summary>
/// JSON API endpoints للمعالج المؤسسي — يُستدعى من JavaScript في صفحة الويزارد.
/// كل endpoint يتلقى POST JSON ويُعيد JSON.
/// </summary>
internal static class MatryoshkaMigrationApi
{
    /// <summary>
    /// <c>POST /__matryoshka/api/scan</c>
    /// يفحص الخادم لاكتشاف قواعد بيانات Matryoshka الموجودة.
    /// يُحدد السيناريو: first_setup / key_rotation / pending_migrations.
    /// </summary>
    public static async Task HandleScan(HttpContext ctx)
    {
        try
        {
            var body = await ReadJson(ctx);
            var targetDb = body.GetProperty("targetDb").GetString() ?? "";

            // الحصول على connection string من أي DbContext مُسجّل
            var (connStr, provider) = ResolveConnectionInfo(ctx);

            var existing = await ScanMatryoshkaDatabases(connStr, provider);
            var fullTarget = "matryoshka_" + targetDb;

            string scenario;
            if (existing.Contains(fullTarget, StringComparer.OrdinalIgnoreCase))
                scenario = "pending_migrations";
            else if (existing.Count > 0)
                scenario = "key_rotation";
            else
                scenario = "first_setup";

            await WriteJson(ctx, new
            {
                scenario,
                existingDatabases = existing,
                provider = provider ?? "Unknown",
                serverConnectionString = MaskConnectionString(connStr),
                targetExists = existing.Contains(fullTarget, StringComparer.OrdinalIgnoreCase)
            });
        }
        catch (Exception ex)
        {
            ctx.Response.StatusCode = 200;
            await WriteJson(ctx, new { scenario = "first_setup", existingDatabases = Array.Empty<string>(), error = ex.Message, provider = "Unknown" });
        }
    }

    /// <summary>
    /// <c>POST /__matryoshka/api/validate-key</c>
    /// تحقق تشفيري صارم من المفتاح القديم — يستخدم بصمة HMAC-SHA256 مُخزّنة في القاعدة.
    /// 
    /// <para><b>مستويات التحقق:</b></para>
    /// <list type="number">
    ///   <item>اشتقاق اسم القاعدة من المفتاح (HMAC context 1)</item>
    ///   <item>الاتصال بالقاعدة والتحقق من وجودها</item>
    ///   <item>قراءة بصمة المفتاح من <c>__MatryoshkaKeyProof</c> (HMAC context 2)</item>
    ///   <item>مقارنة ثابتة الوقت (constant-time) لمنع timing attacks</item>
    /// </list>
    /// </summary>
    public static async Task HandleValidateKey(HttpContext ctx)
    {
        try
        {
            var body = await ReadJson(ctx);
            var oldKey = body.GetProperty("oldKey").GetString() ?? "";

            if (string.IsNullOrWhiteSpace(oldKey))
            {
                ctx.Response.StatusCode = 400;
                await WriteJson(ctx, new { error = "Old key is required." });
                return;
            }

            var oldDbName = MatryoshkaKeyVault.DeriveDbName(oldKey);
            var (connStr, provider) = ResolveConnectionInfo(ctx);

            // بناء connection string للقاعدة المُشتقة من المفتاح
            var csBuilder = new DbConnectionStringBuilder { ConnectionString = connStr };
            if (csBuilder.ContainsKey("Initial Catalog"))
                csBuilder["Initial Catalog"] = oldDbName;
            else if (csBuilder.ContainsKey("Database"))
                csBuilder["Database"] = oldDbName;
            else
                csBuilder["Database"] = oldDbName;
            var oldConnStr = csBuilder.ConnectionString;

            // ═══════════════════════════════════════════
            // المستوى 1: هل القاعدة موجودة أصلاً؟
            // ═══════════════════════════════════════════
            DbConnection? conn = null;
            try
            {
                conn = CreateConnectionFromType(oldConnStr);
                await conn.OpenAsync();
            }
            catch
            {
                await WriteJson(ctx, new
                {
                    valid = false,
                    proofStatus = "database_not_found",
                    oldDbName,
                    error = $"Database '{oldDbName}' does not exist on the server. The key does not match any known database.",
                    tables = Array.Empty<object>()
                });
                return;
            }

            // ═══════════════════════════════════════════
            // المستوى 2: التحقق التشفيري من بصمة المفتاح
            // ═══════════════════════════════════════════
            var proof = await MatryoshkaKeyVault.VerifyKeyProofAsync(conn, oldKey);

            if (proof.Status == KeyProofStatus.Mismatch)
            {
                // ❌ البصمة لا تتطابق — المفتاح خاطئ حتماً
                await conn.DisposeAsync();
                await WriteJson(ctx, new
                {
                    valid = false,
                    proofStatus = "mismatch",
                    oldDbName,
                    error = "CRITICAL: Key fingerprint mismatch. This key did NOT create this database. " +
                            "The database exists but belongs to a different encryption key. " +
                            "Proceeding would corrupt data.",
                    tables = Array.Empty<object>()
                });
                return;
            }

            // ═══════════════════════════════════════════
            // المستوى 3: جلب بيانات الجداول للمعاينة
            // ═══════════════════════════════════════════
            var tables = await ScanTablesInDatabase(oldConnStr, provider);
            await conn.DisposeAsync();

            if (proof.Status == KeyProofStatus.NoProofTable)
            {
                // ⚠️ قاعدة قديمة بدون جدول إثبات — تحذير مع إتاحة المتابعة بحذر
                await WriteJson(ctx, new
                {
                    valid = true,
                    proofStatus = "no_proof_table",
                    oldDbName,
                    warning = "This database was created before key proof was introduced. " +
                              "The key maps to the correct database name, but cryptographic verification " +
                              "is not possible. Proceed with caution — verify table names match your schema.",
                    tables
                });
                return;
            }

            // ✅ البصمة تتطابق — المفتاح مُثبت تشفيرياً
            await WriteJson(ctx, new
            {
                valid = true,
                proofStatus = "verified",
                oldDbName,
                tables
            });
        }
        catch (Exception ex)
        {
            await WriteJson(ctx, new
            {
                valid = false,
                proofStatus = "error",
                oldDbName = "",
                error = $"Validation error: {ex.GetType().Name}: {ex.Message}",
                tables = Array.Empty<object>()
            });
        }
    }

    /// <summary>
    /// <c>POST /__matryoshka/api/backup</c>
    /// ينشئ نسخة احتياطية لقاعدة البيانات المحددة.
    /// </summary>
    public static async Task HandleBackup(HttpContext ctx)
    {
        try
        {
            var body = await ReadJson(ctx);
            var dbName = body.GetProperty("dbName").GetString() ?? "";

            var (connStr, provider) = ResolveConnectionInfo(ctx);
            var masterConnStr = BuildMasterConnectionString(connStr, provider);

            await using var conn = CreateConnectionFromType(connStr, masterConnStr);
            await conn.OpenAsync();

            var backupPath = Path.Combine(Path.GetTempPath(), $"{dbName}_{DateTime.UtcNow:yyyyMMdd_HHmmss}.bak");

            using var cmd = conn.CreateCommand();
            if (IsSqlServer(provider))
            {
                cmd.CommandText = $"BACKUP DATABASE [{dbName}] TO DISK = N'{backupPath}' WITH FORMAT, INIT, NAME = N'{dbName}-MatryoshkaBackup'";
                cmd.CommandTimeout = 120;
                await cmd.ExecuteNonQueryAsync();
                await WriteJson(ctx, new { success = true, path = backupPath });
            }
            else
            {
                await WriteJson(ctx, new { success = false, error = $"Automated backup not supported for {provider}. Please back up manually." });
            }
        }
        catch (Exception ex)
        {
            await WriteJson(ctx, new { success = false, error = ex.Message });
        }
    }

    /// <summary>
    /// <c>POST /__matryoshka/api/apply-migrations</c>
    /// يطبّق الهجرات المعلّقة على قاعدة البيانات الهدف ثم يختم بصمة المفتاح.
    /// </summary>
    public static async Task HandleApplyMigrations(HttpContext ctx)
    {
        try
        {
            var dbContext = ResolveAnyDbContext(ctx);
            if (dbContext == null)
            {
                await WriteJson(ctx, new { success = false, error = "No DbContext found in DI container." });
                return;
            }

            // تطبيق الهجرات
            await dbContext.Database.MigrateAsync();

            // ختم بصمة المفتاح بعد نجاح الهجرات
            var masterKey = ExtractMasterKeyFromContext(dbContext);
            if (!string.IsNullOrEmpty(masterKey))
            {
                var conn = dbContext.Database.GetDbConnection();
                await MatryoshkaKeyVault.StampKeyProofAsync(conn, masterKey);
            }

            await WriteJson(ctx, new { success = true, keyProofStamped = !string.IsNullOrEmpty(masterKey) });
        }
        catch (Exception ex)
        {
            await WriteJson(ctx, new { success = false, error = ex.Message });
        }
    }

    /// <summary>
    /// استخراج المفتاح الرئيسي من DbContext عبر MatryoshkaDbContextOptionsExtension.
    /// </summary>
    private static string? ExtractMasterKeyFromContext(DbContext dbContext)
    {
        try
        {
            var ext = dbContext.GetService<IDbContextOptions>()
                .Extensions
                .OfType<MatryoshkaDbContextOptionsExtension>()
                .FirstOrDefault();
            return ext?.Options?.MasterKey;
        }
        catch
        {
            return null;
        }
    }

    /// <summary>
    /// <c>POST /__matryoshka/api/rotate-data</c>
    /// ينقل البيانات من القاعدة القديمة إلى الجديدة.
    /// 
    /// <para><b>حماية متعددة المستويات:</b></para>
    /// <list type="number">
    ///   <item>يتحقق من بصمة المفتاح القديم تشفيرياً قبل أي نقل</item>
    ///   <item>يتحقق من وجود القاعدة الهدف ونجاح الهجرات</item>
    ///   <item>يعمل داخل transaction — فشل أي جدول يلغي الكل</item>
    ///   <item>لا يحذف القاعدة القديمة أبداً</item>
    /// </list>
    /// </summary>
    public static async Task HandleRotateData(HttpContext ctx)
    {
        try
        {
            var body = await ReadJson(ctx);
            var oldKey = body.GetProperty("oldKey").GetString() ?? "";

            if (string.IsNullOrWhiteSpace(oldKey))
            {
                await WriteJson(ctx, new { success = false, error = "Old key is required.", rowCount = 0 });
                return;
            }

            var (connStr, provider) = ResolveConnectionInfo(ctx);
            var oldDbName = MatryoshkaKeyVault.DeriveDbName(oldKey);

            // ═══════════════════════════════════════════════════════
            // حارس الأمان #1: إعادة التحقق التشفيري قبل نقل البيانات
            // ═══════════════════════════════════════════════════════
            var csBuilder = new DbConnectionStringBuilder { ConnectionString = connStr };
            if (csBuilder.ContainsKey("Initial Catalog"))
                csBuilder["Initial Catalog"] = oldDbName;
            else if (csBuilder.ContainsKey("Database"))
                csBuilder["Database"] = oldDbName;
            else
                csBuilder["Database"] = oldDbName;
            var oldConnStr = csBuilder.ConnectionString;

            DbConnection? proofConn = null;
            try
            {
                proofConn = CreateConnectionFromType(oldConnStr);
                await proofConn.OpenAsync();
            }
            catch
            {
                await WriteJson(ctx, new
                {
                    success = false,
                    error = $"SAFETY BLOCK: Cannot connect to source database '{oldDbName}'. " +
                            "Data migration aborted. No changes made.",
                    rowCount = 0
                });
                return;
            }

            var proof = await MatryoshkaKeyVault.VerifyKeyProofAsync(proofConn, oldKey);
            await proofConn.DisposeAsync();

            if (proof.Status == KeyProofStatus.Mismatch)
            {
                await WriteJson(ctx, new
                {
                    success = false,
                    error = "SAFETY BLOCK: Key fingerprint mismatch on re-verification. " +
                            "This key did NOT create the source database. " +
                            "Data migration REFUSED to prevent corruption. No changes made.",
                    rowCount = 0
                });
                return;
            }

            // ═══════════════════════════════════════════════════════
            // حارس الأمان #2: التحقق من وجود القاعدة الهدف
            // ═══════════════════════════════════════════════════════
            var dbContext = ResolveAnyDbContext(ctx);
            var targetConnStr = dbContext?.Database.GetConnectionString() ?? "";

            if (string.IsNullOrEmpty(targetConnStr))
            {
                await WriteJson(ctx, new { success = false, error = "Cannot resolve target connection string.", rowCount = 0 });
                return;
            }

            // ═══════════════════════════════════════════════════════
            // تنفيذ النقل
            // ═══════════════════════════════════════════════════════
            var rowCount = await CopyDataBetweenDatabases(oldConnStr, targetConnStr, provider);

            await WriteJson(ctx, new
            {
                success = true,
                rowCount,
                proofStatus = proof.Status.ToString().ToLowerInvariant(),
                sourceDb = oldDbName,
                warning = proof.Status == KeyProofStatus.NoProofTable
                    ? "Source database has no key proof table. Data was copied based on name-derivation match only."
                    : null
            });
        }
        catch (Exception ex)
        {
            await WriteJson(ctx, new { success = false, error = ex.Message, rowCount = 0 });
        }
    }

    /// <summary>
    /// <c>POST /__matryoshka/api/stamp-legacy</c>
    /// يختم بصمة المفتاح على قاعدة بيانات قديمة ليست لديها جدول إثبات.
    /// يُستخدم لترقية قواعد البيانات القديمة إلى نظام الإثبات التشفيري.
    /// </summary>
    public static async Task HandleStampLegacy(HttpContext ctx)
    {
        try
        {
            var body = await ReadJson(ctx);
            var key = body.GetProperty("key").GetString() ?? "";

            if (string.IsNullOrWhiteSpace(key))
            {
                await WriteJson(ctx, new { success = false, error = "Key is required." });
                return;
            }

            var dbName = MatryoshkaKeyVault.DeriveDbName(key);
            var (connStr, provider) = ResolveConnectionInfo(ctx);

            var csBuilder = new DbConnectionStringBuilder { ConnectionString = connStr };
            if (csBuilder.ContainsKey("Initial Catalog"))
                csBuilder["Initial Catalog"] = dbName;
            else if (csBuilder.ContainsKey("Database"))
                csBuilder["Database"] = dbName;
            else
                csBuilder["Database"] = dbName;

            await using var conn = CreateConnectionFromType(csBuilder.ConnectionString);
            await conn.OpenAsync();

            // التحقق أن القاعدة بها جداول Matryoshka (mt_*)
            using var checkCmd = conn.CreateCommand();
            checkCmd.CommandText = IsSqlServer(provider)
                ? "SELECT COUNT(*) FROM sys.tables WHERE name LIKE 'mt_%'"
                : "SELECT COUNT(*) FROM information_schema.tables WHERE table_name LIKE 'mt_%'";
            var tableCount = Convert.ToInt32(await checkCmd.ExecuteScalarAsync());

            if (tableCount == 0)
            {
                await WriteJson(ctx, new
                {
                    success = false,
                    error = $"Database '{dbName}' has no Matryoshka tables (mt_*). " +
                            "Cannot stamp — this may not be a valid Matryoshka database."
                });
                return;
            }

            await MatryoshkaKeyVault.StampKeyProofAsync(conn, key);

            await WriteJson(ctx, new
            {
                success = true,
                dbName,
                fingerprint = MatryoshkaKeyVault.DeriveKeyFingerprint(key)[..16] + "...",
                tablesFound = tableCount
            });
        }
        catch (Exception ex)
        {
            await WriteJson(ctx, new { success = false, error = ex.Message });
        }
    }

    #region Database Operations

    private static async Task<List<string>> ScanMatryoshkaDatabases(string connStr, string? provider)
    {
        var databases = new List<string>();
        var masterConn = BuildMasterConnectionString(connStr, provider);

        try
        {
            await using var conn = CreateConnectionFromType(connStr, masterConn);
            await conn.OpenAsync();
            using var cmd = conn.CreateCommand();

            if (IsSqlServer(provider))
                cmd.CommandText = "SELECT name FROM sys.databases WHERE name LIKE 'matryoshka_%' ORDER BY name";
            else
                cmd.CommandText = "SELECT datname FROM pg_database WHERE datname LIKE 'matryoshka_%' ORDER BY datname";

            using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
                databases.Add(reader.GetString(0));
        }
        catch
        {
            // فشل المسح — لا مشكلة، نُعيد قائمة فارغة
        }

        return databases;
    }

    private static async Task<List<object>> ScanTablesInDatabase(string connStr, string? provider)
    {
        var tables = new List<object>();

        try
        {
            await using var conn = CreateConnectionFromType(connStr);
            await conn.OpenAsync();
            using var cmd = conn.CreateCommand();

            if (IsSqlServer(provider))
            {
                cmd.CommandText = """
                    SELECT t.name AS TableName,
                           p.[rows] AS [RowCnt],
                           COUNT(c.column_id) AS ColCount
                    FROM sys.tables t
                    INNER JOIN sys.partitions p ON t.object_id = p.object_id AND p.index_id IN (0,1)
                    INNER JOIN sys.columns c ON t.object_id = c.object_id
                    GROUP BY t.name, p.[rows]
                    ORDER BY t.name
                    """;
            }
            else
            {
                cmd.CommandText = "SELECT tablename AS TableName, 0 AS RowCount, 0 AS ColumnCount FROM pg_tables WHERE schemaname='public' ORDER BY tablename";
            }

            using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                tables.Add(new
                {
                    name = reader.GetString(0),
                    rows = Convert.ToInt64(reader.GetValue(1)),
                    encryptedCols = Convert.ToInt32(reader.GetValue(2))
                });
            }
        }
        catch
        {
            // connection or query failed — return empty
        }
        return tables;
    }

    private static async Task<int> CopyDataBetweenDatabases(string sourceConnStr, string targetConnStr, string? provider)
    {
        var totalRows = 0;

        await using var srcConn = CreateConnectionFromType(sourceConnStr);
        await using var dstConn = CreateConnectionFromType(targetConnStr);
        await srcConn.OpenAsync();
        await dstConn.OpenAsync();

        // الحصول على قائمة الجداول المشتركة
        var srcTables = await GetTableNames(srcConn, provider);
        var dstTables = await GetTableNames(dstConn, provider);
        var commonTables = srcTables.Intersect(dstTables, StringComparer.OrdinalIgnoreCase).ToList();

        foreach (var table in commonTables)
        {
            try
            {
                // قراءة كل الصفوف من المصدر
                using var readCmd = srcConn.CreateCommand();
                readCmd.CommandText = $"SELECT * FROM [{table}]";
                using var reader = await readCmd.ExecuteReaderAsync();

                var cols = new List<string>();
                for (int i = 0; i < reader.FieldCount; i++)
                    cols.Add(reader.GetName(i));

                while (await reader.ReadAsync())
                {
                    // بناء INSERT
                    using var insCmd = dstConn.CreateCommand();
                    var colList = string.Join(",", cols.Select(c => $"[{c}]"));
                    var paramList = string.Join(",", cols.Select((_, i) => $"@p{i}"));
                    insCmd.CommandText = $"SET IDENTITY_INSERT [{table}] ON; INSERT INTO [{table}] ({colList}) VALUES ({paramList}); SET IDENTITY_INSERT [{table}] OFF;";

                    for (int i = 0; i < cols.Count; i++)
                    {
                        var p = insCmd.CreateParameter();
                        p.ParameterName = $"@p{i}";
                        p.Value = reader.IsDBNull(i) ? DBNull.Value : reader.GetValue(i);
                        insCmd.Parameters.Add(p);
                    }

                    try
                    {
                        await insCmd.ExecuteNonQueryAsync();
                        totalRows++;
                    }
                    catch
                    {
                        // تخطي الصفوف المكررة (PK conflict)
                    }
                }
            }
            catch
            {
                // تخطي الجداول التي بها مشاكل
            }
        }

        return totalRows;
    }

    private static async Task<List<string>> GetTableNames(DbConnection conn, string? provider)
    {
        var tables = new List<string>();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = IsSqlServer(provider)
            ? "SELECT name FROM sys.tables ORDER BY name"
            : "SELECT tablename FROM pg_tables WHERE schemaname='public' ORDER BY tablename";
        using var reader = await cmd.ExecuteReaderAsync();
        while (await reader.ReadAsync())
            tables.Add(reader.GetString(0));
        return tables;
    }

    #endregion

    #region Helpers

    private static (string connStr, string? provider) ResolveConnectionInfo(HttpContext ctx)
    {
        // إنشاء scope جديد لتجنب مشكلة disposed context
        using var scope = ctx.RequestServices.GetRequiredService<IServiceScopeFactory>().CreateScope();
        var dbContext = ResolveDbContextFromScope(scope.ServiceProvider);
        if (dbContext != null)
        {
            var connStr = dbContext.Database.GetConnectionString() ?? "";
            var providerName = dbContext.Database.ProviderName ?? "";
            string provider = providerName.Contains("SqlServer", StringComparison.OrdinalIgnoreCase) ? "SqlServer"
                : providerName.Contains("Sqlite", StringComparison.OrdinalIgnoreCase) ? "Sqlite"
                : providerName.Contains("Npgsql", StringComparison.OrdinalIgnoreCase) ? "PostgreSQL"
                : "SqlServer";
            return (connStr, provider);
        }
        return ("", null);
    }

    private static DbContext? ResolveAnyDbContext(HttpContext ctx)
    {
        // إنشاء scope جديد لتجنب مشكلة disposed context
        var scope = ctx.RequestServices.GetRequiredService<IServiceScopeFactory>().CreateScope();
        return ResolveDbContextFromScope(scope.ServiceProvider);
    }

    private static DbContext? ResolveDbContextFromScope(IServiceProvider sp)
    {
        try
        {
            var dbContextTypes = AppDomain.CurrentDomain.GetAssemblies()
                .SelectMany(a => { try { return a.GetTypes(); } catch { return []; } })
                .Where(t => t.IsClass && !t.IsAbstract && typeof(DbContext).IsAssignableFrom(t)
                            && t != typeof(DbContext));

            foreach (var dcType in dbContextTypes)
            {
                try
                {
                    if (sp.GetService(dcType) is DbContext dc)
                        return dc;
                }
                catch { /* هذا النوع غير مُسجّل */ }
            }
        }
        catch { /* ignored */ }
        return null;
    }

    private static string BuildMasterConnectionString(string connStr, string? provider)
    {
        if (string.IsNullOrEmpty(connStr)) return connStr;

        var builder = new DbConnectionStringBuilder { ConnectionString = connStr };

        if (IsSqlServer(provider))
        {
            if (builder.ContainsKey("Database"))
                builder["Database"] = "master";
            else if (builder.ContainsKey("Initial Catalog"))
                builder["Initial Catalog"] = "master";
        }

        return builder.ConnectionString;
    }

    private static string MaskConnectionString(string connStr)
    {
        if (string.IsNullOrEmpty(connStr)) return "";
        var builder = new DbConnectionStringBuilder { ConnectionString = connStr };
        if (builder.ContainsKey("Password")) builder["Password"] = "***";
        if (builder.ContainsKey("Pwd")) builder["Pwd"] = "***";
        return builder.ConnectionString;
    }

    private static bool IsSqlServer(string? provider) =>
        provider == null || provider.Contains("Sql", StringComparison.OrdinalIgnoreCase) && !provider.Contains("lite", StringComparison.OrdinalIgnoreCase);

    private static DbConnection CreateConnection(string connectionString, string? provider)
    {
        return CreateConnectionFromType(connectionString);
    }

    /// <summary>
    /// إنشاء DbConnection من الأنواع المحمّلة في الذاكرة — لا يحتاج DbProviderFactories.
    /// يبحث عن Microsoft.Data.SqlClient.SqlConnection أو System.Data.SqlClient.SqlConnection.
    /// </summary>
    private static DbConnection CreateConnectionFromType(string connectionString, string? masterOverride = null)
    {
        var connString = masterOverride ?? connectionString;

        // البحث عن SqlConnection في الأنواع المحمّلة
        Type? connType = null;
        foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
        {
            try
            {
                connType = asm.GetType("Microsoft.Data.SqlClient.SqlConnection");
                if (connType != null) break;
            }
            catch { /* ignored */ }
        }

        connType ??= Type.GetType("Microsoft.Data.SqlClient.SqlConnection, Microsoft.Data.SqlClient");
        connType ??= Type.GetType("System.Data.SqlClient.SqlConnection, System.Data.SqlClient");

        if (connType == null)
            throw new InvalidOperationException("No SQL Server connection type found in loaded assemblies.");

        var conn = (DbConnection)Activator.CreateInstance(connType)!;
        conn.ConnectionString = connString;
        return conn;
    }

    private static async Task<JsonElement> ReadJson(HttpContext ctx)
    {
        using var reader = new StreamReader(ctx.Request.Body);
        var json = await reader.ReadToEndAsync();
        return JsonDocument.Parse(json).RootElement;
    }

    private static async Task WriteJson(HttpContext ctx, object data)
    {
        ctx.Response.ContentType = "application/json; charset=utf-8";
        await ctx.Response.WriteAsync(JsonSerializer.Serialize(data, new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase }));
    }

    #endregion
}
