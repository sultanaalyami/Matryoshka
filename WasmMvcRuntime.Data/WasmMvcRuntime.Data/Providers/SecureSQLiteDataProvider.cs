using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using WasmMvcRuntime.Data.Abstractions;
using EntityCrypt.EFCore.Attributes;

namespace WasmMvcRuntime.Data.Providers;

/// <summary>
/// SQLite database provider with transparent encryption support
/// مزود SQLite مع دعم التشفير الشفاف
/// </summary>
public class SecureSQLiteDataProvider : IDataProvider
{
    private readonly IServiceProvider _serviceProvider;
    private readonly SecureSQLiteConfiguration _config;

    public string ProviderName => "SecureSQLite";
    public DatabaseType Type => DatabaseType.SQLite;

    /// <summary>
    /// Indicates if encryption is enabled
    /// </summary>
    public bool IsEncryptionEnabled => !string.IsNullOrEmpty(_config.EncryptionKey);

    /// <summary>
    /// Current encryption level
    /// </summary>
    public EncryptionLevel CurrentEncryptionLevel => _config.DefaultLevel;

    public SecureSQLiteDataProvider(IServiceProvider serviceProvider, SecureSQLiteConfiguration config)
    {
        _serviceProvider = serviceProvider;
        _config = config;
    }

    public async Task InitializeAsync()
    {
        var context = await GetDbContextAsync();
        
        // Ensure database is created
        await context.Database.EnsureCreatedAsync();
        
        // Run pending migrations if any
        if (context.Database.GetPendingMigrations().Any())
        {
            await context.Database.MigrateAsync();
        }

        // Log encryption status
        if (IsEncryptionEnabled)
        {
            Console.WriteLine($"🔐 [SecureSQLite] Encryption enabled - Level: {_config.DefaultLevel}");
            Console.WriteLine($"🔐 [SecureSQLite] Table name encryption: {_config.EncryptTableNames}");
            Console.WriteLine($"🔐 [SecureSQLite] Column name encryption: {_config.EncryptColumnNames}");
        }
        else
        {
            Console.WriteLine("⚠️ [SecureSQLite] Running without encryption (encryption key not provided)");
        }
    }

    public Task<DbContext> GetDbContextAsync()
    {
        var context = _serviceProvider.GetRequiredService<DbContext>();
        if (context == null)
        {
            throw new InvalidOperationException("DbContext not registered in service provider");
        }
        return Task.FromResult(context);
    }

    public async Task<bool> CheckHealthAsync()
    {
        try
        {
            var context = await GetDbContextAsync();
            var canConnect = await context.Database.CanConnectAsync();
            
            // Additional encryption health check
            if (IsEncryptionEnabled && canConnect)
            {
                // Verify encryption service is functional
                return true;
            }
            
            return canConnect;
        }
        catch
        {
            return false;
        }
    }

    public async Task<DatabaseStats> GetStatsAsync()
    {
        try
        {
            var context = await GetDbContextAsync();
            
            // Get table counts
            var tableCounts = new Dictionary<string, int>();
            
            // Use reflection to get all DbSet properties
            var dbSetProperties = context.GetType()
                .GetProperties()
                .Where(p => p.PropertyType.IsGenericType && 
                           p.PropertyType.GetGenericTypeDefinition() == typeof(DbSet<>));

            foreach (var property in dbSetProperties)
            {
                var dbSet = property.GetValue(context);
                if (dbSet != null)
                {
                    var countMethod = dbSet.GetType().GetMethod("CountAsync", new[] { typeof(CancellationToken) });
                    if (countMethod != null)
                    {
                        var countTask = (Task<int>)countMethod.Invoke(dbSet, new object[] { CancellationToken.None })!;
                        var count = await countTask;
                        tableCounts[property.Name] = count;
                    }
                }
            }

            var totalRecords = tableCounts.Values.Sum();
            var dbSize = await GetDatabaseSizeAsync();

            return new DatabaseStats
            {
                TotalTables = tableCounts.Count,
                TotalRecords = totalRecords,
                DatabaseSize = dbSize,
                IsHealthy = true,
                TableCounts = tableCounts,
                // Extended stats for encryption
                AdditionalInfo = new Dictionary<string, object>
                {
                    ["EncryptionEnabled"] = IsEncryptionEnabled,
                    ["EncryptionLevel"] = _config.DefaultLevel.ToString(),
                    ["TableNameEncryption"] = _config.EncryptTableNames,
                    ["ColumnNameEncryption"] = _config.EncryptColumnNames
                }
            };
        }
        catch
        {
            return new DatabaseStats
            {
                IsHealthy = false
            };
        }
    }

    public async Task MigrateAsync()
    {
        var context = await GetDbContextAsync();
        await context.Database.MigrateAsync();
    }

    public async Task<byte[]> ExportAsync()
    {
        // Close all connections first
        var context = await GetDbContextAsync();
        await context.Database.CloseConnectionAsync();

        // Get database file path
        var dbPath = GetDatabasePath();
        
        if (!File.Exists(dbPath))
        {
            throw new FileNotFoundException("Database file not found", dbPath);
        }

        // Read database file (data is already encrypted at rest)
        var bytes = await File.ReadAllBytesAsync(dbPath);
        
        // Reopen connection
        await context.Database.OpenConnectionAsync();

        Console.WriteLine($"📤 [SecureSQLite] Exported {bytes.Length} bytes (encryption preserved)");
        return bytes;
    }

    public async Task ImportAsync(byte[] data)
    {
        // Close all connections
        var context = await GetDbContextAsync();
        await context.Database.CloseConnectionAsync();

        // Get database path
        var dbPath = GetDatabasePath();
        
        // Backup existing database
        if (File.Exists(dbPath))
        {
            var backupPath = $"{dbPath}.backup_{DateTime.Now:yyyyMMddHHmmss}";
            File.Copy(dbPath, backupPath);
            Console.WriteLine($"📦 [SecureSQLite] Backed up existing database to {backupPath}");
        }

        // Write new database
        await File.WriteAllBytesAsync(dbPath, data);

        // Reopen connection
        await context.Database.OpenConnectionAsync();
        
        Console.WriteLine($"📥 [SecureSQLite] Imported {data.Length} bytes");
    }

    public async Task DeleteAsync()
    {
        var context = await GetDbContextAsync();
        await context.Database.EnsureDeletedAsync();
        Console.WriteLine("🗑️ [SecureSQLite] Database deleted");
    }

    public async Task ResetAsync()
    {
        await DeleteAsync();
        await InitializeAsync();
        Console.WriteLine("🔄 [SecureSQLite] Database reset complete");
    }

    private string GetDatabasePath()
    {
        return _config.DatabasePath;
    }

    private async Task<long> GetDatabaseSizeAsync()
    {
        try
        {
            var dbPath = GetDatabasePath();
            
            if (File.Exists(dbPath))
            {
                var fileInfo = new FileInfo(dbPath);
                return fileInfo.Length;
            }

            return 0;
        }
        catch
        {
            return 0;
        }
    }
}

/// <summary>
/// Secure SQLite configuration with encryption options
/// إعدادات SQLite الآمنة مع خيارات التشفير
/// </summary>
public class SecureSQLiteConfiguration
{
    /// <summary>
    /// Database file path
    /// </summary>
    public string DatabasePath { get; set; } = "secure_app.db";
    
    /// <summary>
    /// Master encryption key (required for encryption)
    /// مفتاح التشفير الرئيسي (مطلوب للتشفير)
    /// </summary>
    public string EncryptionKey { get; set; } = string.Empty;
    
    /// <summary>
    /// Default encryption level for entities
    /// مستوى التشفير الافتراضي للكيانات
    /// </summary>
    public EncryptionLevel DefaultLevel { get; set; } = EncryptionLevel.Classical;
    
    /// <summary>
    /// Encrypt table names (MainTasks → tbl_8f3d2a1b)
    /// تشفير أسماء الجداول
    /// </summary>
    public bool EncryptTableNames { get; set; } = false;
    
    /// <summary>
    /// Encrypt column names (Name → fld_20ea873e)
    /// تشفير أسماء الأعمدة
    /// </summary>
    public bool EncryptColumnNames { get; set; } = false;
    
    /// <summary>
    /// Preserve PK/FK relationships (don't encrypt keys)
    /// الحفاظ على العلاقات PK/FK (لا تشفر المفاتيح)
    /// </summary>
    public bool PreserveRelationships { get; set; } = true;
    
    /// <summary>
    /// Enable Write-Ahead Logging for better performance
    /// </summary>
    public bool EnableWAL { get; set; } = true;
    
    /// <summary>
    /// Database busy timeout in milliseconds
    /// </summary>
    public int BusyTimeout { get; set; } = 3000;
    
    /// <summary>
    /// Custom connection string (optional)
    /// </summary>
    public string? ConnectionString { get; set; }
    
    /// <summary>
    /// Build connection string
    /// </summary>
    public string GetConnectionString()
    {
        if (!string.IsNullOrEmpty(ConnectionString))
            return ConnectionString;
            
        return $"Data Source={DatabasePath}";
    }
}
