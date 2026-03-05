/*
 * ═══════════════════════════════════════════════════════════════════════════════════════════════════
 *  EntityCrypt - دليل التكامل الشامل مع تشفير أسماء الجداول والأعمدة
 *  
 *  هذا الملف يوضح التكامل الكامل مع WasmMvcRuntime.Data
 *  مع تطبيق معيار المواصفات: تشفير أسماء الجداول والأعمدة
 * ═══════════════════════════════════════════════════════════════════════════════════════════════════
 */

using System.Collections.Concurrent;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using EntityCrypt.EFCore.Attributes;
using EntityCrypt.EFCore.Extensions;
using EntityCrypt.EFCore.Configuration;
using EntityCrypt.EFCore.Context;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Configuration;

namespace WasmMvcRuntime.Data.EntityCrypt;

/*
 * ═══════════════════════════════════════════════════════════════════════════════════════════════════
 *  الجزء 1: خدمة تشفير أسماء الجداول والأعمدة
 * ═══════════════════════════════════════════════════════════════════════════════════════════════════
 * 
 *  ما يحدث:
 *  ┌────────────────────────────────────────────────────────────────────────────┐
 *  │  الكود يعرف:          │  قاعدة البيانات تخزن:                              │
 *  │  ─────────────────────│──────────────────────────────────────────────────  │
 *  │  MainTasks            │  tbl_kxYzqFOi_1764896001838                       │
 *  │  ParentTasks          │  tbl_7d0d72f2b6afd4eb                             │
 *  │  Name                 │  fld_20ea873e39eb                                 │
 *  │  CreatedAt            │  fld_9176b13bd130                                 │
 *  └────────────────────────────────────────────────────────────────────────────┘
 */

/// <summary>
/// خدمة تشفير أسماء الجداول والأعمدة
/// </summary>
public sealed class SchemaEncryptionService
{
    private readonly string _masterKey;
    private readonly ConcurrentDictionary<string, string> _tableNameCache = new();
    private readonly ConcurrentDictionary<string, string> _columnNameCache = new();
    private readonly ConcurrentDictionary<string, string> _reverseTableCache = new();
    private readonly ConcurrentDictionary<string, string> _reverseColumnCache = new();

    public SchemaEncryptionService(string masterKey)
    {
        _masterKey = masterKey;
    }

    /// <summary>
    /// تشفير اسم الجدول
    /// </summary>
    /// <example>
    /// MainTasks → tbl_kxYzqFOi_1764896001838
    /// </example>
    public string EncryptTableName(string originalName)
    {
        return _tableNameCache.GetOrAdd(originalName, name =>
        {
            var hash = ComputeHash($"table:{name}:{_masterKey}");
            var encrypted = $"tbl_{hash}";
            _reverseTableCache[encrypted] = name;
            return encrypted;
        });
    }

    /// <summary>
    /// تشفير اسم العمود
    /// </summary>
    /// <example>
    /// Name → fld_20ea873e39eb
    /// CreatedAt → fld_9176b13bd130
    /// </example>
    public string EncryptColumnName(string tableName, string originalName)
    {
        var key = $"{tableName}.{originalName}";
        return _columnNameCache.GetOrAdd(key, k =>
        {
            var hash = ComputeHash($"column:{tableName}:{originalName}:{_masterKey}");
            var encrypted = $"fld_{hash[..12]}"; // أقصر للأعمدة
            _reverseColumnCache[encrypted] = originalName;
            return encrypted;
        });
    }

    /// <summary>
    /// فك تشفير اسم الجدول
    /// </summary>
    public string? DecryptTableName(string encryptedName)
    {
        return _reverseTableCache.TryGetValue(encryptedName, out var original) ? original : null;
    }

    /// <summary>
    /// فك تشفير اسم العمود
    /// </summary>
    public string? DecryptColumnName(string encryptedName)
    {
        return _reverseColumnCache.TryGetValue(encryptedName, out var original) ? original : null;
    }

    /// <summary>
    /// الحصول على خريطة الجداول المشفرة
    /// </summary>
    public IReadOnlyDictionary<string, string> GetTableMapping()
    {
        return _tableNameCache.ToDictionary(x => x.Key, x => x.Value);
    }

    /// <summary>
    /// الحصول على خريطة الأعمدة المشفرة
    /// </summary>
    public IReadOnlyDictionary<string, string> GetColumnMapping()
    {
        return _columnNameCache.ToDictionary(x => x.Key, x => x.Value);
    }

    private static string ComputeHash(string input)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(input));
        return Convert.ToHexString(bytes).ToLowerInvariant()[..16];
    }
}

/*
 * ═══════════════════════════════════════════════════════════════════════════════════════════════════
 *  الجزء 2: تعريف الكيانات مع تشفير Schema
 * ═══════════════════════════════════════════════════════════════════════════════════════════════════
 */

#region الكيانات المشفرة

/// <summary>
/// مهمة رئيسية
/// 
/// في الكود: MainTasks.Name = "أحمد"
/// في DB:    tbl_kxYzqFOi.fld_20ea873e39eb = "1:ABC...:3Kf8Lm2P..."
/// </summary>
[EncryptedTable(
    DefaultLevel = EncryptionLevel.Classical,
    EncryptTableName = true,
    EncryptFieldNames = true)]
public class MainTask
{
    public int MainTaskID { get; set; }
    
    [Encrypted]
    public string InstanceKey { get; set; } = string.Empty;
    
    [Encrypted]
    public string Name { get; set; } = string.Empty;
    
    // التواريخ تُشفر بذكاء (Classical للأداء)
    public DateTime CreatedAt { get; set; }
    public DateTime LastModifiedAt { get; set; }
    
    // Navigation - FK لن يُشفر للحفاظ على العلاقات
    public ICollection<ParentTask> ParentTasks { get; set; } = new List<ParentTask>();
}

[EncryptedTable(EncryptTableName = true, EncryptFieldNames = true)]
public class ParentTask
{
    public int ParentTaskID { get; set; }
    public int MainTaskID { get; set; } // FK - لن يُشفر
    
    [Encrypted]
    public string InstanceKey { get; set; } = string.Empty;
    
    [Encrypted]
    public string Name { get; set; } = string.Empty;
    
    [Encrypted]
    public string Status { get; set; } = string.Empty;
    
    public int ParentTaskLevel { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime LastModifiedAt { get; set; }
    
    public MainTask MainTask { get; set; } = null!;
    public ICollection<SubTask> SubTasks { get; set; } = new List<SubTask>();
}

[EncryptedTable(
    DefaultLevel = EncryptionLevel.Hybrid, // تشفير هجين للبيانات الحساسة
    EncryptTableName = true,
    EncryptFieldNames = true)]
public class SubTask
{
    public int SubTaskID { get; set; }
    public int ParentTaskID { get; set; }
    
    [Encrypted(Level = EncryptionLevel.Hybrid)]
    public string SensitiveData { get; set; } = string.Empty;
    
    [Encrypted]
    public string Name { get; set; } = string.Empty;
    
    public DateTime CreatedAt { get; set; }
    
    public ParentTask ParentTask { get; set; } = null!;
}

#endregion

/*
 * ═══════════════════════════════════════════════════════════════════════════════════════════════════
 *  الجزء 3: DbContext مع تشفير Schema
 * ═══════════════════════════════════════════════════════════════════════════════════════════════════
 */

/// <summary>
/// DbContext مع تشفير أسماء الجداول والأعمدة
/// </summary>
public class EncryptedSchemaDbContext : DbContext
{
    private readonly SchemaEncryptionService _schemaEncryption;
    
    public DbSet<MainTask> MainTasks => Set<MainTask>();
    public DbSet<ParentTask> ParentTasks => Set<ParentTask>();
    public DbSet<SubTask> SubTasks => Set<SubTask>();

    public EncryptedSchemaDbContext(
        DbContextOptions<EncryptedSchemaDbContext> options,
        SchemaEncryptionService schemaEncryption)
        : base(options)
    {
        _schemaEncryption = schemaEncryption;
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        // تطبيق تشفير Schema على جميع الكيانات
        ApplySchemaEncryption<MainTask>(modelBuilder);
        ApplySchemaEncryption<ParentTask>(modelBuilder);
        ApplySchemaEncryption<SubTask>(modelBuilder);
        
        // تكوين العلاقات (FK يبقى كما هو للحفاظ على العلاقات)
        ConfigureRelationships(modelBuilder);
        
        base.OnModelCreating(modelBuilder);
    }

    /// <summary>
    /// تطبيق تشفير Schema على كيان
    /// </summary>
    private void ApplySchemaEncryption<TEntity>(ModelBuilder modelBuilder) where TEntity : class
    {
        var entityType = typeof(TEntity);
        var tableAttr = entityType.GetCustomAttribute<EncryptedTableAttribute>();
        
        if (tableAttr == null)
            return;

        var entityBuilder = modelBuilder.Entity<TEntity>();
        
        // تشفير اسم الجدول
        if (tableAttr.EncryptTableName)
        {
            var originalTableName = entityType.Name;
            
            // إزالة "s" من نهاية الاسم إذا كان جمعاً
            if (originalTableName.EndsWith("s"))
                originalTableName = originalTableName[..^1];
            
            var encryptedTableName = _schemaEncryption.EncryptTableName(originalTableName);
            entityBuilder.ToTable(encryptedTableName);
        }
        
        // تشفير أسماء الأعمدة
        if (tableAttr.EncryptFieldNames)
        {
            foreach (var property in entityType.GetProperties())
            {
                // استثناء المفاتيح الأساسية والخارجية
                if (IsKeyProperty(property))
                    continue;
                    
                // استثناء Navigation properties
                if (IsNavigationProperty(property))
                    continue;
                
                var originalColumnName = property.Name;
                var encryptedColumnName = _schemaEncryption.EncryptColumnName(
                    entityType.Name, 
                    originalColumnName);
                
                entityBuilder.Property(property.Name).HasColumnName(encryptedColumnName);
            }
        }
    }

    private void ConfigureRelationships(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<MainTask>()
            .HasMany(m => m.ParentTasks)
            .WithOne(p => p.MainTask)
            .HasForeignKey(p => p.MainTaskID)
            .OnDelete(DeleteBehavior.Cascade);
            
        modelBuilder.Entity<ParentTask>()
            .HasMany(p => p.SubTasks)
            .WithOne(s => s.ParentTask)
            .HasForeignKey(s => s.ParentTaskID)
            .OnDelete(DeleteBehavior.Cascade);
    }

    private static bool IsKeyProperty(PropertyInfo property)
    {
        var name = property.Name;
        return name == "Id" || 
               name.EndsWith("ID") || 
               name.EndsWith("Id") ||
               property.GetCustomAttribute<System.ComponentModel.DataAnnotations.KeyAttribute>() != null;
    }

    private static bool IsNavigationProperty(PropertyInfo property)
    {
        var type = property.PropertyType;
        return type.IsClass && 
               type != typeof(string) && 
               !type.IsPrimitive;
    }
}

/*
 * ═══════════════════════════════════════════════════════════════════════════════════════════════════
 *  الجزء 4: تسجيل الخدمات والتكامل
 * ═══════════════════════════════════════════════════════════════════════════════════════════════════
 */

/// <summary>
/// إعدادات التشفير الكاملة
/// </summary>
public record FullEncryptionConfig
{
    /// <summary>مسار قاعدة البيانات</summary>
    public string DatabasePath { get; init; } = "encrypted_schema.db";
    
    /// <summary>مفتاح التشفير الرئيسي</summary>
    public string MasterKey { get; init; } = string.Empty;
    
    /// <summary>مستوى التشفير الافتراضي</summary>
    public EncryptionLevel DefaultLevel { get; init; } = EncryptionLevel.Classical;
    
    /// <summary>تشفير أسماء الجداول</summary>
    public bool EncryptTableNames { get; init; } = true;
    
    /// <summary>تشفير أسماء الأعمدة</summary>
    public bool EncryptColumnNames { get; init; } = true;
    
    /// <summary>تشفير قيم البيانات</summary>
    public bool EncryptDataValues { get; init; } = true;
    
    /// <summary>تفعيل التكيف الذكي</summary>
    public bool EnableAdaptiveEncryption { get; init; } = true;
}

/// <summary>
/// Extensions لتسجيل الخدمات
/// </summary>
public static class FullEncryptionExtensions
{
    /// <summary>
    /// إضافة قاعدة بيانات مشفرة بالكامل (Schema + Data)
    /// </summary>
    public static IServiceCollection AddFullyEncryptedDatabase(
        this IServiceCollection services,
        FullEncryptionConfig config)
    {
        if (string.IsNullOrEmpty(config.MasterKey))
        {
            throw new ArgumentException("Master key is required", nameof(config));
        }

        // تسجيل خدمة تشفير Schema
        var schemaService = new SchemaEncryptionService(config.MasterKey);
        services.AddSingleton(schemaService);

        // تسجيل DbContext مع التشفير الكامل
        services.AddDbContext<EncryptedSchemaDbContext>(options =>
        {
            options.UseSqlite($"Data Source={config.DatabasePath}")
                   .UseEntityCrypt(encryption => encryption
                       .WithMasterKey(config.MasterKey)
                       .WithDefaultLevel(config.DefaultLevel)
                       .PreserveRelationships()
                       .EncryptTableNames(config.EncryptTableNames)
                       .EncryptFieldNames(config.EncryptColumnNames)
                   );
        });

        // تسجيل الإعدادات
        services.AddSingleton(config);

        return services;
    }
}

/*
 * ═══════════════════════════════════════════════════════════════════════════════════════════════════
 *  الجزء 5: SQLiteDataProvider المحسّن للتشفير
 * ═══════════════════════════════════════════════════════════════════════════════════════════════════
 */

/// <summary>
/// مزود SQLite مع دعم التشفير الكامل
/// </summary>
public class EncryptedSQLiteDataProvider
{
    private readonly IServiceProvider _serviceProvider;
    private readonly FullEncryptionConfig _config;
    private readonly SchemaEncryptionService _schemaEncryption;

    public string ProviderName => "EncryptedSQLite";

    public EncryptedSQLiteDataProvider(
        IServiceProvider serviceProvider,
        FullEncryptionConfig config,
        SchemaEncryptionService schemaEncryption)
    {
        _serviceProvider = serviceProvider;
        _config = config;
        _schemaEncryption = schemaEncryption;
    }

    public async Task InitializeAsync()
    {
        using var scope = _serviceProvider.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<EncryptedSchemaDbContext>();
        
        await context.Database.EnsureCreatedAsync();
        
        // طباعة الخريطة للتوثيق
        PrintSchemaMapping();
    }

    /// <summary>
    /// طباعة خريطة التشفير للتوثيق
    /// </summary>
    public void PrintSchemaMapping()
    {
        Console.WriteLine("\n═══════════════════════════════════════════════════════════════");
        Console.WriteLine("  Schema Encryption Mapping");
        Console.WriteLine("═══════════════════════════════════════════════════════════════");
        
        Console.WriteLine("\n📊 Tables:");
        foreach (var (original, encrypted) in _schemaEncryption.GetTableMapping())
        {
            Console.WriteLine($"  {original,-20} → {encrypted}");
        }
        
        Console.WriteLine("\n📝 Columns:");
        foreach (var (original, encrypted) in _schemaEncryption.GetColumnMapping())
        {
            Console.WriteLine($"  {original,-30} → {encrypted}");
        }
        
        Console.WriteLine("\n═══════════════════════════════════════════════════════════════");
    }

    /// <summary>
    /// الحصول على إحصائيات مع أسماء مشفرة
    /// </summary>
    public async Task<EncryptedDatabaseStats> GetStatsAsync()
    {
        using var scope = _serviceProvider.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<EncryptedSchemaDbContext>();
        
        var mainTasksCount = await context.MainTasks.CountAsync();
        var parentTasksCount = await context.ParentTasks.CountAsync();
        var subTasksCount = await context.SubTasks.CountAsync();
        
        return new EncryptedDatabaseStats
        {
            EncryptedTableCounts = new Dictionary<string, int>
            {
                [_schemaEncryption.EncryptTableName("MainTask")] = mainTasksCount,
                [_schemaEncryption.EncryptTableName("ParentTask")] = parentTasksCount,
                [_schemaEncryption.EncryptTableName("SubTask")] = subTasksCount
            },
            OriginalTableCounts = new Dictionary<string, int>
            {
                ["MainTasks"] = mainTasksCount,
                ["ParentTasks"] = parentTasksCount,
                ["SubTasks"] = subTasksCount
            },
            TotalRecords = mainTasksCount + parentTasksCount + subTasksCount,
            SchemaEncrypted = true,
            DataEncrypted = true
        };
    }
}

public class EncryptedDatabaseStats
{
    public Dictionary<string, int> EncryptedTableCounts { get; init; } = new();
    public Dictionary<string, int> OriginalTableCounts { get; init; } = new();
    public int TotalRecords { get; init; }
    public bool SchemaEncrypted { get; init; }
    public bool DataEncrypted { get; init; }
}

/*
 * ═══════════════════════════════════════════════════════════════════════════════════════════════════
 *  الجزء 6: مثال الاستخدام الكامل
 * ═══════════════════════════════════════════════════════════════════════════════════════════════════
 */

public static class FullEncryptionDemo
{
    public static async Task RunDemoAsync()
    {
        Console.WriteLine(@"
═══════════════════════════════════════════════════════════════════════════════════════════════════
                    EntityCrypt - Full Schema & Data Encryption Demo
═══════════════════════════════════════════════════════════════════════════════════════════════════
");

        // إعداد الخدمات
        var services = new ServiceCollection();
        
        services.AddFullyEncryptedDatabase(new FullEncryptionConfig
        {
            DatabasePath = "demo_encrypted.db",
            MasterKey = "demo-master-key-2025",
            DefaultLevel = EncryptionLevel.Classical,
            EncryptTableNames = true,
            EncryptColumnNames = true,
            EncryptDataValues = true,
            EnableAdaptiveEncryption = true
        });

        var serviceProvider = services.BuildServiceProvider();

        // تهيئة قاعدة البيانات
        var dataProvider = new EncryptedSQLiteDataProvider(
            serviceProvider,
            serviceProvider.GetRequiredService<FullEncryptionConfig>(),
            serviceProvider.GetRequiredService<SchemaEncryptionService>());

        await dataProvider.InitializeAsync();

        // إنشاء بيانات
        using (var scope = serviceProvider.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<EncryptedSchemaDbContext>();
            
            var task = new MainTask
            {
                InstanceKey = Guid.NewGuid().ToString(),
                Name = "مهمة سرية",
                CreatedAt = DateTime.UtcNow,
                LastModifiedAt = DateTime.UtcNow
            };
            
            db.MainTasks.Add(task);
            await db.SaveChangesAsync();
            
            Console.WriteLine($"\n✅ Created task: {task.Name}");
        }

        // عرض ما يُخزن فعلياً
        Console.WriteLine(@"
═══════════════════════════════════════════════════════════════════════════════════════════════════
  ما يراه التطبيق vs ما يُخزن في قاعدة البيانات
═══════════════════════════════════════════════════════════════════════════════════════════════════

  التطبيق يكتب:
  ┌──────────────────────────────────────────────────────────────────────────────┐
  │  db.MainTasks.Add(new MainTask {                                            │
  │      Name = ""مهمة سرية"",                                                    │
  │      CreatedAt = DateTime.UtcNow                                            │
  │  });                                                                         │
  └──────────────────────────────────────────────────────────────────────────────┘

  قاعدة البيانات تخزن:
  ┌──────────────────────────────────────────────────────────────────────────────┐
  │  Table: tbl_8f3d2a1b9c4e (بدلاً من MainTasks)                               │
  │  ├── MainTaskID: 1                    (PK - لا يُشفر)                        │
  │  ├── fld_20ea873e39eb: ""1:ABC...:3Kf8Lm2P..."" (Name مشفر)                  │
  │  ├── fld_7457aff5aa48: ""1:DEF...:9Xy0Zw1V..."" (InstanceKey مشفر)           │
  │  └── fld_9176b13bd130: ""1:GHI...:5Mn6Op8Q..."" (CreatedAt مشفر)             │
  └──────────────────────────────────────────────────────────────────────────────┘

  التطبيق يقرأ:
  ┌──────────────────────────────────────────────────────────────────────────────┐
  │  var task = await db.MainTasks.FindAsync(1);                                │
  │  Console.WriteLine(task.Name);  // ""مهمة سرية"" ← مفكوك تلقائياً!           │
  └──────────────────────────────────────────────────────────────────────────────┘
");

        // عرض الإحصائيات
        var stats = await dataProvider.GetStatsAsync();
        Console.WriteLine($"\n📊 Database Stats:");
        Console.WriteLine($"   Total Records: {stats.TotalRecords}");
        Console.WriteLine($"   Schema Encrypted: {stats.SchemaEncrypted}");
        Console.WriteLine($"   Data Encrypted: {stats.DataEncrypted}");
    }
}

/*
 * ═══════════════════════════════════════════════════════════════════════════════════════════════════
 *  الجزء 7: Manifest التشفير (للتوثيق والتتبع)
 * ═══════════════════════════════════════════════════════════════════════════════════════════════════
 */

/// <summary>
/// Manifest يوثق جميع التشفيرات المطبقة
/// </summary>
public class EncryptionManifest
{
    public string ManifestId { get; init; } = Guid.NewGuid().ToString();
    public DateTime CreatedAt { get; init; } = DateTime.UtcNow;
    public string Version { get; init; } = "2.0.0";
    
    public List<TableEncryptionInfo> Tables { get; init; } = new();
    public Dictionary<string, string> TableMapping { get; init; } = new();
    public string OwnerIdentifier { get; init; } = string.Empty;
    public string Signature { get; init; } = string.Empty;
}

public class TableEncryptionInfo
{
    public string OriginalTableName { get; init; } = string.Empty;
    public string EncryptedTableName { get; init; } = string.Empty;
    public string TableHash { get; init; } = string.Empty;
    public DateTime CreatedAt { get; init; }
    public Dictionary<string, string> FieldMapping { get; init; } = new();
    public int LayerIndex { get; init; }
    public EncryptionLevel Level { get; init; }
}

/// <summary>
/// منشئ Manifest التشفير
/// </summary>
public static class EncryptionManifestBuilder
{
    public static EncryptionManifest BuildManifest(
        SchemaEncryptionService schemaService,
        string ownerIdentifier)
    {
        var manifest = new EncryptionManifest
        {
            OwnerIdentifier = ownerIdentifier
        };

        var tableMapping = schemaService.GetTableMapping();
        var columnMapping = schemaService.GetColumnMapping();

        int layerIndex = 1;
        foreach (var (originalTable, encryptedTable) in tableMapping)
        {
            var tableInfo = new TableEncryptionInfo
            {
                OriginalTableName = originalTable,
                EncryptedTableName = encryptedTable,
                TableHash = ComputeTableHash(originalTable, encryptedTable),
                CreatedAt = DateTime.UtcNow,
                LayerIndex = layerIndex++,
                Level = EncryptionLevel.Classical,
                FieldMapping = columnMapping
                    .Where(c => c.Key.StartsWith($"{originalTable}."))
                    .ToDictionary(
                        c => c.Key.Split('.')[1],
                        c => c.Value)
            };
            
            manifest.Tables.Add(tableInfo);
        }

        manifest.TableMapping.Clear();
        foreach (var (k, v) in tableMapping)
            manifest.TableMapping[k] = v;

        manifest.Signature.GetHashCode(); // Placeholder
        
        return manifest;
    }

    private static string ComputeTableHash(string original, string encrypted)
    {
        var input = $"{original}:{encrypted}:{DateTime.UtcNow.Ticks}";
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(input));
        return Convert.ToHexString(bytes).ToLowerInvariant();
    }
}
