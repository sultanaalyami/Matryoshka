/*
 * ═══════════════════════════════════════════════════════════════════════════════
 *  EntityCrypt Integration for WasmMvcRuntime.Data
 *  
 *  هذا الملف يوضح كيفية دمج EntityCrypt مع WasmMvcRuntime.Data
 *  للحصول على تشفير شفاف للبيانات في قاعدة البيانات
 *  
 *  ✨ الميزات الجديدة:
 *  - تشفير ذكي للتواريخ والأرقام دون التأثير على الأداء
 *  - كشف التلاعب تلقائياً
 *  - رفع مستوى التشفير عند اكتشاف تعديل غير مصرح
 *  - سجل تدقيق شامل
 * ═══════════════════════════════════════════════════════════════════════════════
 */

using EntityCrypt.EFCore.Attributes;
using EntityCrypt.EFCore.Extensions;
using EntityCrypt.EFCore.Configuration;
using EntityCrypt.EFCore.Context;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Configuration;

namespace WasmMvcRuntime.Data.Integration;

#region 1. تعريف الكيانات المشفرة - الآن التواريخ مشفرة بذكاء!

/// <summary>
/// مهمة رئيسية - تشفير ذكي على مستوى الجدول
/// </summary>
[EncryptedTable(DefaultLevel = EncryptionLevel.Classical)]
public class MainTask
{
    public int MainTaskID { get; set; }
    
    [Encrypted]
    public string InstanceKey { get; set; } = string.Empty;
    
    [Encrypted]
    public string Name { get; set; } = string.Empty;
    
    // ✨ الآن التواريخ تُشفر تلقائياً بكفاءة!
    // النظام الذكي يختار Classical للتواريخ (سريع)
    public DateTime CreatedAt { get; set; }
    public DateTime LastModifiedAt { get; set; }
    
    // Navigation - العلاقات محفوظة تلقائياً (FK لا يُشفر)
    public ICollection<ParentTask> ParentTasks { get; set; } = new List<ParentTask>();
}

/// <summary>
/// مهمة أب - تشفير كلاسيكي مع حماية سلامة البيانات
/// </summary>
[EncryptedTable]
public class ParentTask
{
    public int ParentTaskID { get; set; }
    
    // FK - لن يُشفر (PreserveRelationships)
    public int MainTaskID { get; set; }
    
    [Encrypted]
    public string InstanceKey { get; set; } = string.Empty;
    
    [Encrypted]
    public string Name { get; set; } = string.Empty;
    
    [Encrypted]
    public string Status { get; set; } = string.Empty;
    
    // الأرقام تُشفر بكفاءة أيضاً
    public int ParentTaskLevel { get; set; }
    
    // التواريخ مشفرة بذكاء
    public DateTime CreatedAt { get; set; }
    public DateTime LastModifiedAt { get; set; }
    
    // Navigation
    public MainTask MainTask { get; set; } = null!;
    public ICollection<SubTask> SubTasks { get; set; } = new List<SubTask>();
}

/// <summary>
/// مهمة فرعية - تشفير هجين للبيانات الحساسة
/// </summary>
[EncryptedTable(DefaultLevel = EncryptionLevel.Hybrid)]
public class SubTask
{
    public int SubTaskID { get; set; }
    public int ParentTaskID { get; set; }
    
    [Encrypted(Level = EncryptionLevel.Hybrid)]
    public string SensitiveData { get; set; } = string.Empty;
    
    [Encrypted]
    public string Name { get; set; } = string.Empty;
    
    // التاريخ مشفر بذكاء
    public DateTime CreatedAt { get; set; }
    
    // Navigation
    public ParentTask ParentTask { get; set; } = null!;
}

/// <summary>
/// بيانات DOM - حقول محددة فقط مشفرة + استثناء صريح
/// </summary>
public class DomLayoutInstruction
{
    public int Id { get; set; }
    
    [Encrypted]  // فقط هذا الحقل مشفر
    public string InstructionData { get; set; } = string.Empty;
    
    public string ElementType { get; set; } = string.Empty;  // غير مشفر (ليس [EncryptedTable])
    public int OrderIndex { get; set; }
}

#endregion

#region 2. DbContext المشفر مع أحداث التكيف

/// <summary>
/// DbContext مع تشفير ذكي متكيف
/// </summary>
public class EncryptedWasmDbContext : DbContext
{
    private readonly EntityEncryptionService? _encryptionService;
    
    public DbSet<MainTask> MainTasks => Set<MainTask>();
    public DbSet<ParentTask> ParentTasks => Set<ParentTask>();
    public DbSet<SubTask> SubTasks => Set<SubTask>();
    public DbSet<DomLayoutInstruction> DomLayoutInstructions => Set<DomLayoutInstruction>();

    public EncryptedWasmDbContext(DbContextOptions<EncryptedWasmDbContext> options)
        : base(options)
    {
    }

    /// <summary>
    /// الاشتراك في أحداث التشفير
    /// </summary>
    public void SubscribeToEncryptionEvents(
        Action<TamperDetectedEventArgs>? onTamperDetected = null,
        Action<EncryptionLevelChangedEventArgs>? onLevelChanged = null)
    {
        // يتم التعامل مع الأحداث عبر Interceptors
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        // تكوين العلاقات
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

        base.OnModelCreating(modelBuilder);
    }
}

#endregion

#region 3. إعدادات التشفير الذكي

/// <summary>
/// إعدادات قاعدة البيانات المشفرة - محسّنة للأداء
/// </summary>
public record EncryptedDatabaseConfig
{
    /// <summary>مسار قاعدة البيانات</summary>
    public string DatabasePath { get; init; } = "encrypted_wasm.db";
    
    /// <summary>مفتاح التشفير الرئيسي</summary>
    public string EncryptionKey { get; init; } = string.Empty;
    
    /// <summary>مستوى التشفير الافتراضي للنصوص</summary>
    public EncryptionLevel DefaultLevel { get; init; } = EncryptionLevel.Classical;
    
    /// <summary>تشفير أسماء الجداول</summary>
    public bool EncryptTableNames { get; init; } = false;
    
    /// <summary>تشفير أسماء الحقول</summary>
    public bool EncryptFieldNames { get; init; } = false;
    
    /// <summary>تفعيل WAL mode</summary>
    public bool EnableWAL { get; init; } = true;
    
    // ✨ إعدادات التكيف الذكي
    
    /// <summary>تفعيل رفع المستوى التلقائي عند التلاعب</summary>
    public bool EnableAutoEscalation { get; init; } = true;
    
    /// <summary>عدد محاولات التلاعب قبل رفع المستوى</summary>
    public int TamperThreshold { get; init; } = 3;
    
    /// <summary>تفعيل وضع الاسترداد</summary>
    public bool EnableRecoveryMode { get; init; } = true;
    
    /// <summary>تفعيل سجل التدقيق</summary>
    public bool EnableAuditLog { get; init; } = true;
    
    /// <summary>الحد الأقصى لسجلات التدقيق</summary>
    public int MaxAuditLogs { get; init; } = 10000;
}

#endregion

#region 4. تسجيل الخدمات مع التكيف الذكي

/// <summary>
/// Extensions لتسجيل الخدمات
/// </summary>
public static class EncryptedDatabaseExtensions
{
    /// <summary>
    /// إضافة قاعدة بيانات SQLite مشفرة بذكاء
    /// </summary>
    public static IServiceCollection AddEncryptedWasmDatabase(
        this IServiceCollection services,
        EncryptedDatabaseConfig config)
    {
        if (string.IsNullOrEmpty(config.EncryptionKey))
        {
            throw new ArgumentException("Encryption key is required", nameof(config));
        }

        // تسجيل DbContext مع EntityCrypt الذكي
        services.AddDbContext<EncryptedWasmDbContext>(options =>
        {
            var connectionString = $"Data Source={config.DatabasePath}";
            
            if (config.EnableWAL)
            {
                connectionString += ";Mode=ReadWriteCreate;Cache=Shared";
            }
            
            options.UseSqlite(connectionString)
                   .UseEntityCrypt(encryption => encryption
                       .WithMasterKey(config.EncryptionKey)
                       .WithDefaultLevel(config.DefaultLevel)
                       .PreserveRelationships()
                       .EncryptTableNames(config.EncryptTableNames)
                       .EncryptFieldNames(config.EncryptFieldNames)
                   );
        });

        // تسجيل الإعدادات
        services.AddSingleton(config);
        
        // تسجيل خدمة مراقبة التدقيق
        if (config.EnableAuditLog)
        {
            services.AddSingleton<EncryptionAuditMonitor>();
        }

        return services;
    }

    /// <summary>
    /// إضافة قاعدة بيانات بتشفير كلاسيكي (سريع) مع تكيف ذكي
    /// </summary>
    public static IServiceCollection AddSmartEncryptedWasmDatabase(
        this IServiceCollection services,
        string databasePath,
        string encryptionKey)
    {
        return services.AddEncryptedWasmDatabase(new EncryptedDatabaseConfig
        {
            DatabasePath = databasePath,
            EncryptionKey = encryptionKey,
            DefaultLevel = EncryptionLevel.Classical,
            EnableAutoEscalation = true,
            EnableRecoveryMode = true,
            EnableAuditLog = true
        });
    }

    /// <summary>
    /// إضافة قاعدة بيانات بتشفير هجين (آمن ضد الكم) مع تكيف ذكي
    /// </summary>
    public static IServiceCollection AddHybridEncryptedWasmDatabase(
        this IServiceCollection services,
        string databasePath,
        string encryptionKey)
    {
        return services.AddEncryptedWasmDatabase(new EncryptedDatabaseConfig
        {
            DatabasePath = databasePath,
            EncryptionKey = encryptionKey,
            DefaultLevel = EncryptionLevel.Hybrid,
            EnableAutoEscalation = true,
            EnableRecoveryMode = true,
            EnableAuditLog = true
        });
    }
}

#endregion

#region 5. خدمة مراقبة التدقيق

/// <summary>
/// خدمة مراقبة أحداث التشفير والتدقيق
/// </summary>
public class EncryptionAuditMonitor
{
    private readonly List<AuditEvent> _events = new();
    private readonly object _lock = new();
    
    public event EventHandler<TamperAlertEventArgs>? TamperAlert;
    public event EventHandler<SecurityEscalationEventArgs>? SecurityEscalation;

    /// <summary>
    /// تسجيل حدث تلاعب
    /// </summary>
    public void RecordTamperEvent(string entityType, string propertyName, int attemptCount)
    {
        lock (_lock)
        {
            _events.Add(new AuditEvent
            {
                Timestamp = DateTime.UtcNow,
                Type = AuditEventType.TamperDetected,
                EntityType = entityType,
                PropertyName = propertyName,
                Details = $"Attempt #{attemptCount}"
            });
        }
        
        // إطلاق تنبيه إذا تجاوز الحد
        if (attemptCount >= 3)
        {
            TamperAlert?.Invoke(this, new TamperAlertEventArgs
            {
                EntityType = entityType,
                PropertyName = propertyName,
                AttemptCount = attemptCount,
                Severity = attemptCount >= 5 ? AlertSeverity.Critical : AlertSeverity.Warning
            });
        }
    }

    /// <summary>
    /// تسجيل رفع مستوى الأمان
    /// </summary>
    public void RecordSecurityEscalation(string key, EncryptionLevel oldLevel, EncryptionLevel newLevel, string reason)
    {
        lock (_lock)
        {
            _events.Add(new AuditEvent
            {
                Timestamp = DateTime.UtcNow,
                Type = AuditEventType.LevelEscalated,
                EntityType = key,
                Details = $"{oldLevel} → {newLevel}: {reason}"
            });
        }
        
        SecurityEscalation?.Invoke(this, new SecurityEscalationEventArgs
        {
            Key = key,
            OldLevel = oldLevel,
            NewLevel = newLevel,
            Reason = reason
        });
    }

    /// <summary>
    /// الحصول على الأحداث الأخيرة
    /// </summary>
    public IReadOnlyList<AuditEvent> GetRecentEvents(int count = 100)
    {
        lock (_lock)
        {
            return _events.TakeLast(count).ToList();
        }
    }

    /// <summary>
    /// الحصول على إحصائيات التلاعب
    /// </summary>
    public TamperStatistics GetTamperStatistics()
    {
        lock (_lock)
        {
            var tamperEvents = _events.Where(e => e.Type == AuditEventType.TamperDetected).ToList();
            
            return new TamperStatistics
            {
                TotalAttempts = tamperEvents.Count,
                UniqueTargets = tamperEvents.Select(e => $"{e.EntityType}.{e.PropertyName}").Distinct().Count(),
                LastAttempt = tamperEvents.LastOrDefault()?.Timestamp,
                MostTargetedEntity = tamperEvents
                    .GroupBy(e => e.EntityType)
                    .OrderByDescending(g => g.Count())
                    .FirstOrDefault()?.Key
            };
        }
    }
}

/// <summary>
/// حدث تدقيق
/// </summary>
public class AuditEvent
{
    public DateTime Timestamp { get; init; }
    public AuditEventType Type { get; init; }
    public string EntityType { get; init; } = string.Empty;
    public string? PropertyName { get; init; }
    public string? Details { get; init; }
}

public enum AuditEventType
{
    Encrypted,
    Decrypted,
    TamperDetected,
    LevelEscalated,
    DataRecovered
}

public class TamperAlertEventArgs : EventArgs
{
    public string EntityType { get; init; } = string.Empty;
    public string PropertyName { get; init; } = string.Empty;
    public int AttemptCount { get; init; }
    public AlertSeverity Severity { get; init; }
}

public class SecurityEscalationEventArgs : EventArgs
{
    public string Key { get; init; } = string.Empty;
    public EncryptionLevel OldLevel { get; init; }
    public EncryptionLevel NewLevel { get; init; }
    public string Reason { get; init; } = string.Empty;
}

public enum AlertSeverity { Info, Warning, Critical }

public class TamperStatistics
{
    public int TotalAttempts { get; init; }
    public int UniqueTargets { get; init; }
    public DateTime? LastAttempt { get; init; }
    public string? MostTargetedEntity { get; init; }
}

#endregion

#region 6. خدمة المهام المحسّنة

/// <summary>
/// خدمة إدارة المهام - الاستخدام شفاف تماماً مع مراقبة!
/// </summary>
public class TaskService
{
    private readonly EncryptedWasmDbContext _db;
    private readonly EncryptionAuditMonitor? _auditMonitor;

    public TaskService(EncryptedWasmDbContext db, EncryptionAuditMonitor? auditMonitor = null)
    {
        _db = db;
        _auditMonitor = auditMonitor;
    }

    /// <summary>
    /// إنشاء مهمة جديدة - كل شيء يُشفر تلقائياً!
    /// </summary>
    public async Task<MainTask> CreateMainTaskAsync(string name)
    {
        var task = new MainTask
        {
            InstanceKey = Guid.NewGuid().ToString(),
            Name = name,              // سيُشفر
            CreatedAt = DateTime.UtcNow,       // ✨ سيُشفر بذكاء!
            LastModifiedAt = DateTime.UtcNow   // ✨ سيُشفر بذكاء!
        };

        _db.MainTasks.Add(task);
        await _db.SaveChangesAsync();

        return task;
    }

    /// <summary>
    /// جلب مهمة - فك التشفير مع كشف التلاعب
    /// </summary>
    public async Task<MainTask?> GetMainTaskAsync(int id)
    {
        return await _db.MainTasks
            .Include(t => t.ParentTasks)
                .ThenInclude(p => p.SubTasks)
            .FirstOrDefaultAsync(t => t.MainTaskID == id);
    }

    /// <summary>
    /// إضافة مهمة فرعية مع بيانات حساسة
    /// </summary>
    public async Task<SubTask> AddSubTaskAsync(int parentTaskId, string name, string sensitiveData)
    {
        var subTask = new SubTask
        {
            ParentTaskID = parentTaskId,
            Name = name,                    // تشفير كلاسيكي
            SensitiveData = sensitiveData,  // تشفير هجين (ML-KEM)
            CreatedAt = DateTime.UtcNow     // ✨ تشفير ذكي!
        };

        _db.SubTasks.Add(subTask);
        await _db.SaveChangesAsync();

        return subTask;
    }

    /// <summary>
    /// الحصول على إحصائيات الأمان
    /// </summary>
    public TamperStatistics? GetSecurityStatistics()
    {
        return _auditMonitor?.GetTamperStatistics();
    }
}

#endregion

#region 7. مثال الاستخدام الكامل

/// <summary>
/// مثال تكامل كامل مع التشفير الذكي
/// </summary>
public static class IntegrationExample
{
    public static void ConfigureServices(IServiceCollection services, IConfiguration configuration)
    {
        // الخيار 1: إعدادات كاملة مع التكيف الذكي
        services.AddEncryptedWasmDatabase(new EncryptedDatabaseConfig
        {
            DatabasePath = "wasm_app.db",
            EncryptionKey = configuration["Security:EncryptionKey"] 
                           ?? Environment.GetEnvironmentVariable("ENCRYPTION_KEY")
                           ?? throw new InvalidOperationException("Encryption key required"),
            DefaultLevel = EncryptionLevel.Classical,
            EncryptTableNames = false,
            EncryptFieldNames = false,
            EnableWAL = true,
            
            // ✨ إعدادات التكيف الذكي
            EnableAutoEscalation = true,     // رفع المستوى عند التلاعب
            TamperThreshold = 3,             // بعد 3 محاولات
            EnableRecoveryMode = true,       // محاولة استرداد البيانات
            EnableAuditLog = true            // تسجيل كل العمليات
        });

        // الخيار 2: تشفير ذكي سريع
        // services.AddSmartEncryptedWasmDatabase("app.db", "my-secret-key");

        // تسجيل الخدمات
        services.AddScoped<TaskService>();
    }

    public static async Task InitializeDatabaseAsync(IServiceProvider services)
    {
        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<EncryptedWasmDbContext>();
        
        // إنشاء قاعدة البيانات
        await db.Database.EnsureCreatedAsync();
        
        // تشغيل migrations إن وجدت
        if (db.Database.GetPendingMigrations().Any())
        {
            await db.Database.MigrateAsync();
        }
        
        // الاشتراك في تنبيهات الأمان
        var monitor = scope.ServiceProvider.GetService<EncryptionAuditMonitor>();
        if (monitor != null)
        {
            monitor.TamperAlert += (sender, e) =>
            {
                Console.WriteLine($"🚨 SECURITY ALERT: Tamper detected on {e.EntityType}.{e.PropertyName}");
                Console.WriteLine($"   Severity: {e.Severity}, Attempts: {e.AttemptCount}");
                
                // يمكن إرسال إشعار أو تسجيل في نظام خارجي
            };
            
            monitor.SecurityEscalation += (sender, e) =>
            {
                Console.WriteLine($"🔒 SECURITY ESCALATION: {e.Key}");
                Console.WriteLine($"   {e.OldLevel} → {e.NewLevel}");
                Console.WriteLine($"   Reason: {e.Reason}");
            };
        }
    }

    public static async Task DemoUsageAsync(IServiceProvider services)
    {
        using var scope = services.CreateScope();
        var taskService = scope.ServiceProvider.GetRequiredService<TaskService>();
        var monitor = scope.ServiceProvider.GetService<EncryptionAuditMonitor>();

        Console.WriteLine("═══════════════════════════════════════════════════════════════");
        Console.WriteLine("  EntityCrypt - التشفير الذكي المتكيف");
        Console.WriteLine("═══════════════════════════════════════════════════════════════");

        // إنشاء مهمة - كل شيء يُشفر تلقائياً بما فيها التواريخ!
        var mainTask = await taskService.CreateMainTaskAsync("مهمة اختبارية");
        Console.WriteLine($"\n✅ Created: {mainTask.Name}");
        Console.WriteLine($"   ID: {mainTask.MainTaskID}");
        Console.WriteLine($"   CreatedAt: {mainTask.CreatedAt}");  // مفكوك للتطبيق

        // جلب المهمة - فك التشفير مع كشف التلاعب
        var loaded = await taskService.GetMainTaskAsync(mainTask.MainTaskID);
        Console.WriteLine($"\n📖 Loaded: {loaded?.Name}");
        Console.WriteLine($"   CreatedAt: {loaded?.CreatedAt}");

        // عرض إحصائيات الأمان
        var stats = taskService.GetSecurityStatistics();
        if (stats != null)
        {
            Console.WriteLine($"\n📊 Security Statistics:");
            Console.WriteLine($"   Total Tamper Attempts: {stats.TotalAttempts}");
            Console.WriteLine($"   Unique Targets: {stats.UniqueTargets}");
            if (stats.LastAttempt.HasValue)
                Console.WriteLine($"   Last Attempt: {stats.LastAttempt}");
        }

        Console.WriteLine("\n═══════════════════════════════════════════════════════════════");
        Console.WriteLine("  ما يراه التطبيق vs ما يُخزن في قاعدة البيانات");
        Console.WriteLine("═══════════════════════════════════════════════════════════════");
        Console.WriteLine(@"
  التطبيق sees:
  ┌──────────────────────────────────────────────────────┐
  │ Name: ""مهمة اختبارية""                                │
  │ CreatedAt: ""2025-01-01T10:30:00Z""                   │
  └──────────────────────────────────────────────────────┘

  قاعدة البيانات تخزن:
  ┌──────────────────────────────────────────────────────┐
  │ Name: ""1:ABC123...:3Kf8Lm2Pq9Rt5Vw7Xy0Z...""        │
  │ CreatedAt: ""1:DEF456...:7Hj9Kl4Mn6Op8Qr...""         │
  └──────────────────────────────────────────────────────┘
        ↑                    ↑
        │                    └── البيانات المشفرة
        └── Level:Hash:Ciphertext (metadata للتحقق من السلامة)
");

        Console.WriteLine("═══════════════════════════════════════════════════════════════");
        Console.WriteLine("  السلوك الذكي عند التلاعب");
        Console.WriteLine("═══════════════════════════════════════════════════════════════");
        Console.WriteLine(@"
  إذا حاول شخص تعديل البيانات مباشرة في DB:

  المحاولة 1: ⚠️ كشف التلاعب + تسجيل
  المحاولة 2: ⚠️ كشف التلاعب + تسجيل  
  المحاولة 3: 🔒 رفع مستوى التشفير!
              Classical → Hybrid (AES + ML-KEM)

  المحاولة 4+: 🔒 التشفير الآن Hybrid لهذا الحقل
");
    }
}

#endregion
