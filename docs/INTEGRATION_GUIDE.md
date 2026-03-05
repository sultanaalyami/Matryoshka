# 🔐 EntityCrypt - دليل التكامل الشامل

## 📚 جدول المحتويات

1. [نظرة عامة](#نظرة-عامة)
2. [البنية المعمارية](#البنية-المعمارية)
3. [مستويات التشفير](#مستويات-التشفير)
4. [سمات التشفير](#سمات-التشفير)
5. [التكامل مع EF Core](#التكامل-مع-ef-core)
6. [سيناريو WasmMvcRuntime.Data](#سيناريو-wasmmvcruntimedata)
7. [أفضل الممارسات](#أفضل-الممارسات)
8. [الأداء](#الأداء)

---

## نظرة عامة

**EntityCrypt** هي مكتبة تشفير شفافة لـ Entity Framework Core توفر:

- ✅ تشفير تلقائي عند الحفظ
- ✅ فك تشفير تلقائي عند القراءة
- ✅ دعم التشفير الكلاسيكي (AES-256)
- ✅ دعم التشفير الهجين (AES + ML-KEM)
- ✅ الحفاظ على العلاقات (PK/FK)
- ✅ صفر تغيير في كود التطبيق

---

## البنية المعمارية

```
┌─────────────────────────────────────────────────────────────────┐
│                         التطبيق                                  │
│                                                                 │
│   var customer = new Customer { Name = "أحمد" };               │
│   db.Customers.Add(customer);                                   │
│   await db.SaveChangesAsync();                                  │
└─────────────────────────────────────────────────────────────────┘
                              │
                              ▼
┌─────────────────────────────────────────────────────────────────┐
│                    Entity Framework Core                         │
│                                                                 │
│   DbContext → ChangeTracker → SaveChanges                       │
└─────────────────────────────────────────────────────────────────┘
                              │
                              ▼
┌─────────────────────────────────────────────────────────────────┐
│                    EntityCrypt.EFCore                            │
│                                                                 │
│   ┌─────────────────────┐    ┌─────────────────────┐           │
│   │ SaveChanges         │    │ Materialization     │           │
│   │ Interceptor         │    │ Interceptor         │           │
│   │                     │    │                     │           │
│   │ Entity → Encrypt    │    │ Row → Decrypt       │           │
│   └─────────────────────┘    └─────────────────────┘           │
│                              │                                  │
│              ┌───────────────┴───────────────┐                 │
│              │                               │                 │
│              ▼                               ▼                 │
│   ┌─────────────────────┐    ┌─────────────────────┐           │
│   │ EntityCrypt.Core    │    │ EntityCrypt.Core    │           │
│   │                     │    │                     │           │
│   │ AES-256-CBC         │    │ ML-KEM-768          │           │
│   │ (Classical)         │    │ (Post-Quantum)      │           │
│   └─────────────────────┘    └─────────────────────┘           │
└─────────────────────────────────────────────────────────────────┘
                              │
                              ▼
┌─────────────────────────────────────────────────────────────────┐
│                      قاعدة البيانات                              │
│                                                                 │
│   { "Name": "3Kf8Lm2Pq9Rt5Vw7Xy0Z..." }  ← مشفر               │
└─────────────────────────────────────────────────────────────────┘
```

---

## مستويات التشفير

### 1. Classical (AES-256-CBC)

```csharp
[Encrypted(Level = EncryptionLevel.Classical)]
public string Name { get; set; }
```

| المقياس | القيمة |
|---------|--------|
| الخوارزمية | AES-256-CBC |
| حجم المفتاح | 256 بت |
| سرعة التشفير | ~1.3 µs |
| سرعة فك التشفير | ~3.3 µs |
| الحماية ضد الكم | ❌ |

### 2. Hybrid (AES-256 + ML-KEM-768)

```csharp
[Encrypted(Level = EncryptionLevel.Hybrid)]
public string SSN { get; set; }
```

| المقياس | القيمة |
|---------|--------|
| الخوارزمية | AES-256 + ML-KEM-768 |
| حجم المفتاح | 256 بت + 2400 بايت |
| سرعة التشفير | ~30 µs |
| سرعة فك التشفير | ~76 µs |
| الحماية ضد الكم | ✅ |

### 3. PostQuantum (ML-KEM فقط)

```csharp
[Encrypted(Level = EncryptionLevel.PostQuantum)]
public string TopSecret { get; set; }
```

| المقياس | القيمة |
|---------|--------|
| الخوارزمية | ML-KEM-768 (FIPS 203) |
| حجم المفتاح العام | 1,184 بايت |
| حجم المفتاح الخاص | 2,400 بايت |
| سرعة التشفير | ~25 µs |
| الحماية ضد الكم | ✅✅ |

---

## سمات التشفير

### `[Encrypted]` - تشفير حقل

```csharp
public class Customer
{
    public int Id { get; set; }
    
    [Encrypted]  // تشفير كلاسيكي افتراضي
    public string Name { get; set; }
    
    [Encrypted(Level = EncryptionLevel.Hybrid)]  // تشفير هجين
    public string Email { get; set; }
    
    [Encrypted(Searchable = true)]  // قابل للبحث
    public string Phone { get; set; }
}
```

### `[EncryptedTable]` - تشفير جدول كامل

```csharp
[EncryptedTable(DefaultLevel = EncryptionLevel.Classical)]
public class SensitiveData
{
    public int Id { get; set; }
    public string Field1 { get; set; }  // مشفر تلقائياً
    public string Field2 { get; set; }  // مشفر تلقائياً
    
    [NoEncrypt]
    public DateTime CreatedAt { get; set; }  // مستثنى
}
```

### `[EncryptedDatabase]` - تشفير قاعدة البيانات

```csharp
[EncryptedDatabase(DefaultLevel = EncryptionLevel.Classical)]
public class SecureDbContext : DbContext
{
    // جميع الكيانات مشفرة
}
```

### `[NoEncrypt]` - استثناء من التشفير

```csharp
[EncryptedTable]
public class User
{
    public int Id { get; set; }
    public string Username { get; set; }  // مشفر
    
    [NoEncrypt]
    public DateTime LastLogin { get; set; }  // مستثنى
}
```

### `[EncryptionKey]` - مفتاح مخصص

```csharp
[EncryptionKey("customer-special-key")]
public class Customer
{
    [EncryptionKey("name-key")]
    public string Name { get; set; }
}
```

---

## التكامل مع EF Core

### الإعداد الأساسي

```csharp
// Program.cs أو Startup.cs
services.AddDbContext<AppDbContext>(options =>
    options.UseSqlite("Data Source=app.db")
           .UseEntityCrypt(encryption => encryption
               .WithMasterKey("your-secret-key")
               .WithDefaultLevel(EncryptionLevel.Classical)
               .PreserveRelationships()
           ));
```

### الإعداد المتقدم

```csharp
services.AddDbContext<AppDbContext>(options =>
    options.UseSqlite("Data Source=app.db")
           .UseEntityCrypt(encryption => encryption
               // المفتاح الرئيسي
               .WithMasterKey(Environment.GetEnvironmentVariable("ENCRYPTION_KEY"))
               
               // المستوى الافتراضي
               .WithDefaultLevel(EncryptionLevel.Classical)
               
               // الحفاظ على العلاقات
               .PreserveRelationships()
               
               // تشفير أسماء الجداول
               .EncryptTableNames(false)
               
               // تشفير أسماء الحقول
               .EncryptFieldNames(false)
               
               // مفاتيح مخصصة لكيانات محددة
               .WithEntityKey<Customer>("customer-key")
               .WithEntityKey<Order>("order-key")
               
               // استثناءات
               .ExcludeEntity<AuditLog>()
               .ExcludeProperty<User>("Username")
           ));
```

### الاختصارات

```csharp
// تشفير كلاسيكي سريع
options.UseEntityCryptClassical("my-key");

// تشفير هجين سريع
options.UseEntityCryptHybrid("my-key");
```

---

## سيناريو WasmMvcRuntime.Data

### الخطوة 1: إضافة المرجع

```xml
<!-- WasmMvcRuntime.Data.csproj -->
<ItemGroup>
  <ProjectReference Include="..\..\Matryoshka\src\EntityCrypt.EFCore\EntityCrypt.EFCore.csproj" />
</ItemGroup>
```

### الخطوة 2: تعريف الكيانات المشفرة

```csharp
// WasmMvcRuntime.Data/Entities/SecureEntities.cs
using EntityCrypt.EFCore.Attributes;

namespace WasmMvcRuntime.Data.Entities;

/// <summary>
/// مهمة رئيسية مشفرة
/// </summary>
[EncryptedTable(DefaultLevel = EncryptionLevel.Classical)]
public class MainTask
{
    public int MainTaskID { get; set; }
    
    [Encrypted]
    public string InstanceKey { get; set; }
    
    [Encrypted]
    public string Name { get; set; }
    
    [NoEncrypt]  // لا نشفر التواريخ للأداء
    public DateTime CreatedAt { get; set; }
    
    [NoEncrypt]
    public DateTime LastModifiedAt { get; set; }
    
    // العلاقات - محفوظة تلقائياً
    public ICollection<ParentTask> ParentTasks { get; set; }
}

/// <summary>
/// مهمة أب مشفرة
/// </summary>
[EncryptedTable]
public class ParentTask
{
    public int ParentTaskID { get; set; }
    
    // FK - لن يُشفر (PreserveRelationships)
    public int MainTaskID { get; set; }
    
    [Encrypted]
    public string InstanceKey { get; set; }
    
    [Encrypted]
    public string Name { get; set; }
    
    [Encrypted]
    public string Status { get; set; }
    
    [NoEncrypt]
    public int ParentTaskLevel { get; set; }
    
    [NoEncrypt]
    public DateTime CreatedAt { get; set; }
    
    // Navigation
    public MainTask MainTask { get; set; }
    public ICollection<SubTask> SubTasks { get; set; }
}

/// <summary>
/// مهمة فرعية مشفرة بتشفير هجين (حساسة)
/// </summary>
[EncryptedTable(DefaultLevel = EncryptionLevel.Hybrid)]
public class SubTask
{
    public int SubTaskID { get; set; }
    public int ParentTaskID { get; set; }
    
    [Encrypted(Level = EncryptionLevel.Hybrid)]
    public string SensitiveData { get; set; }
    
    [Encrypted]
    public string Name { get; set; }
    
    // Navigation
    public ParentTask ParentTask { get; set; }
}
```

### الخطوة 3: إنشاء DbContext مشفر

```csharp
// WasmMvcRuntime.Data/Context/EncryptedAppDbContext.cs
using EntityCrypt.EFCore.Extensions;
using Microsoft.EntityFrameworkCore;
using WasmMvcRuntime.Data.Entities;

namespace WasmMvcRuntime.Data.Context;

public class EncryptedAppDbContext : DbContext
{
    private readonly string _encryptionKey;
    
    public DbSet<MainTask> MainTasks => Set<MainTask>();
    public DbSet<ParentTask> ParentTasks => Set<ParentTask>();
    public DbSet<SubTask> SubTasks => Set<SubTask>();
    
    public EncryptedAppDbContext(DbContextOptions<EncryptedAppDbContext> options, string encryptionKey)
        : base(options)
    {
        _encryptionKey = encryptionKey;
    }
    
    protected override void OnConfiguring(DbContextOptionsBuilder options)
    {
        if (!options.IsConfigured)
        {
            options.UseSqlite("Data Source=encrypted_app.db")
                   .UseEntityCrypt(encryption => encryption
                       .WithMasterKey(_encryptionKey)
                       .WithDefaultLevel(EncryptionLevel.Classical)
                       .PreserveRelationships()
                       .EncryptTableNames(false)
                       .EncryptFieldNames(false)
                   );
        }
    }
    
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        // تكوين العلاقات
        modelBuilder.Entity<MainTask>()
            .HasMany(m => m.ParentTasks)
            .WithOne(p => p.MainTask)
            .HasForeignKey(p => p.MainTaskID);
            
        modelBuilder.Entity<ParentTask>()
            .HasMany(p => p.SubTasks)
            .WithOne(s => s.ParentTask)
            .HasForeignKey(s => s.ParentTaskID);
    }
}
```

### الخطوة 4: تحديث SQLiteDataProvider

```csharp
// WasmMvcRuntime.Data/Providers/SecureSQLiteDataProvider.cs
using EntityCrypt.EFCore.Extensions;
using EntityCrypt.EFCore.Attributes;
using Microsoft.EntityFrameworkCore;
using WasmMvcRuntime.Data.Abstractions;

namespace WasmMvcRuntime.Data.Providers;

/// <summary>
/// مزود SQLite مع تشفير شفاف
/// </summary>
public class SecureSQLiteDataProvider : IDataProvider
{
    private readonly IServiceProvider _serviceProvider;
    private readonly SecureSQLiteConfiguration _config;

    public string ProviderName => "SecureSQLite";
    public DatabaseType Type => DatabaseType.SQLite;

    public SecureSQLiteDataProvider(
        IServiceProvider serviceProvider, 
        SecureSQLiteConfiguration config)
    {
        _serviceProvider = serviceProvider;
        _config = config;
    }

    public async Task InitializeAsync()
    {
        var context = await GetDbContextAsync();
        await context.Database.EnsureCreatedAsync();
        
        if (context.Database.GetPendingMigrations().Any())
        {
            await context.Database.MigrateAsync();
        }
    }

    public Task<DbContext> GetDbContextAsync()
    {
        var context = _serviceProvider.GetRequiredService<DbContext>();
        return Task.FromResult(context);
    }

    public async Task<bool> CheckHealthAsync()
    {
        try
        {
            var context = await GetDbContextAsync();
            return await context.Database.CanConnectAsync();
        }
        catch
        {
            return false;
        }
    }

    // ... باقي الطرق كما هي
}

/// <summary>
/// إعدادات SQLite المشفر
/// </summary>
public record SecureSQLiteConfiguration
{
    public string DatabasePath { get; init; } = "secure_app.db";
    public string EncryptionKey { get; init; } = string.Empty;
    public EncryptionLevel DefaultLevel { get; init; } = EncryptionLevel.Classical;
    public bool EncryptTableNames { get; init; } = false;
    public bool EncryptFieldNames { get; init; } = false;
    public bool EnableWAL { get; init; } = true;
}
```

### الخطوة 5: تسجيل الخدمات

```csharp
// WasmMvcRuntime.Data/Extensions/ServiceCollectionExtensions.cs
using EntityCrypt.EFCore.Extensions;
using EntityCrypt.EFCore.Attributes;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using WasmMvcRuntime.Data.Context;
using WasmMvcRuntime.Data.Providers;

namespace WasmMvcRuntime.Data.Extensions;

public static class ServiceCollectionExtensions
{
    /// <summary>
    /// إضافة قاعدة بيانات SQLite مشفرة
    /// </summary>
    public static IServiceCollection AddSecureSQLiteDatabase(
        this IServiceCollection services,
        SecureSQLiteConfiguration config)
    {
        // تسجيل DbContext مع التشفير
        services.AddDbContext<EncryptedAppDbContext>(options =>
            options.UseSqlite($"Data Source={config.DatabasePath}")
                   .UseEntityCrypt(encryption => encryption
                       .WithMasterKey(config.EncryptionKey)
                       .WithDefaultLevel(config.DefaultLevel)
                       .PreserveRelationships()
                       .EncryptTableNames(config.EncryptTableNames)
                       .EncryptFieldNames(config.EncryptFieldNames)
                   ));
        
        // تسجيل DbContext كـ interface
        services.AddScoped<DbContext>(sp => 
            sp.GetRequiredService<EncryptedAppDbContext>());
        
        // تسجيل DataProvider
        services.AddSingleton(config);
        services.AddScoped<IDataProvider, SecureSQLiteDataProvider>();
        
        return services;
    }
    
    /// <summary>
    /// إضافة قاعدة بيانات بتشفير كلاسيكي سريع
    /// </summary>
    public static IServiceCollection AddClassicalEncryptedDatabase(
        this IServiceCollection services,
        string connectionString,
        string encryptionKey)
    {
        return services.AddSecureSQLiteDatabase(new SecureSQLiteConfiguration
        {
            DatabasePath = connectionString,
            EncryptionKey = encryptionKey,
            DefaultLevel = EncryptionLevel.Classical
        });
    }
    
    /// <summary>
    /// إضافة قاعدة بيانات بتشفير هجين (للبيانات الحساسة)
    /// </summary>
    public static IServiceCollection AddHybridEncryptedDatabase(
        this IServiceCollection services,
        string connectionString,
        string encryptionKey)
    {
        return services.AddSecureSQLiteDatabase(new SecureSQLiteConfiguration
        {
            DatabasePath = connectionString,
            EncryptionKey = encryptionKey,
            DefaultLevel = EncryptionLevel.Hybrid
        });
    }
}
```

### الخطوة 6: الاستخدام في التطبيق

```csharp
// Program.cs في Blazor WASM أو أي تطبيق
using WasmMvcRuntime.Data.Extensions;

var builder = WebApplication.CreateBuilder(args);

// إضافة قاعدة بيانات مشفرة
builder.Services.AddSecureSQLiteDatabase(new SecureSQLiteConfiguration
{
    DatabasePath = "app_data.db",
    EncryptionKey = builder.Configuration["EncryptionKey"] 
                    ?? Environment.GetEnvironmentVariable("ENCRYPTION_KEY")
                    ?? throw new InvalidOperationException("Encryption key is required"),
    DefaultLevel = EncryptionLevel.Classical,
    EncryptTableNames = false,
    EncryptFieldNames = false
});

var app = builder.Build();

// تهيئة قاعدة البيانات
using (var scope = app.Services.CreateScope())
{
    var dataProvider = scope.ServiceProvider.GetRequiredService<IDataProvider>();
    await dataProvider.InitializeAsync();
}
```

### الخطوة 7: استخدام الكيانات (شفاف تماماً!)

```csharp
// في أي Controller أو Service
public class TaskService
{
    private readonly EncryptedAppDbContext _db;
    
    public TaskService(EncryptedAppDbContext db)
    {
        _db = db;
    }
    
    public async Task<MainTask> CreateTaskAsync(string name)
    {
        // لا حاجة لأي كود تشفير!
        // التشفير يحدث تلقائياً
        
        var task = new MainTask
        {
            InstanceKey = Guid.NewGuid().ToString(),
            Name = name,  // سيُشفر تلقائياً
            CreatedAt = DateTime.UtcNow,
            LastModifiedAt = DateTime.UtcNow
        };
        
        _db.MainTasks.Add(task);
        await _db.SaveChangesAsync();
        
        return task;
    }
    
    public async Task<MainTask?> GetTaskAsync(int id)
    {
        // فك التشفير يحدث تلقائياً
        return await _db.MainTasks
            .Include(t => t.ParentTasks)
            .FirstOrDefaultAsync(t => t.MainTaskID == id);
    }
    
    public async Task<List<MainTask>> SearchTasksAsync(string searchTerm)
    {
        // البحث يعمل على البيانات المشفرة
        // (للحقول Searchable = true)
        return await _db.MainTasks
            .Where(t => t.Name.Contains(searchTerm))
            .ToListAsync();
    }
}
```

---

## أفضل الممارسات

### 1. إدارة المفاتيح

```csharp
// ❌ لا تفعل هذا أبداً
.WithMasterKey("hardcoded-key-in-code")

// ✅ استخدم متغيرات البيئة
.WithMasterKey(Environment.GetEnvironmentVariable("ENCRYPTION_KEY"))

// ✅ أو Azure Key Vault
.WithKeyProvider(new AzureKeyVaultProvider(vaultUri))

// ✅ أو ملف إعدادات مشفر
.WithMasterKey(configuration.GetValue<string>("Security:EncryptionKey"))
```

### 2. اختيار مستوى التشفير

```csharp
// بيانات عادية (عناوين، أسماء)
[Encrypted(Level = EncryptionLevel.Classical)]
public string Address { get; set; }

// بيانات حساسة (SSN, بطاقات ائتمان)
[Encrypted(Level = EncryptionLevel.Hybrid)]
public string CreditCardNumber { get; set; }

// بيانات سرية للغاية (مفاتيح، كلمات مرور)
[Encrypted(Level = EncryptionLevel.PostQuantum)]
public string ApiSecret { get; set; }
```

### 3. تحسين الأداء

```csharp
// استثنِ الحقول غير الحساسة
[NoEncrypt]
public DateTime CreatedAt { get; set; }

[NoEncrypt]
public int ViewCount { get; set; }

[NoEncrypt]
public bool IsActive { get; set; }

// استخدم Classical للحقول كثيرة القراءة
[Encrypted(Level = EncryptionLevel.Classical)]
public string FrequentlyAccessedField { get; set; }

// استخدم Hybrid للحقول نادرة القراءة
[Encrypted(Level = EncryptionLevel.Hybrid)]
public string RarelyAccessedSensitiveField { get; set; }
```

### 4. التعامل مع العلاقات

```csharp
// الافتراضي: PK/FK لا تُشفر (للحفاظ على العلاقات)
.PreserveRelationships()

// إذا أردت تشفير المفاتيح (غير موصى به!)
.PreserveRelationships(false)
.EncryptPrimaryKeys(true)
```

---

## الأداء

### نتائج Benchmarks الحقيقية (.NET 10)

| العملية | Classical | Hybrid | الفرق |
|---------|-----------|--------|-------|
| Encrypt Field | 1.27 µs | 29.5 µs | 23x |
| Decrypt Field | 3.30 µs | 75.9 µs | 23x |
| Encrypt Row (5 fields) | 12.0 µs | - | - |
| Decrypt Row (5 fields) | 29.2 µs | - | - |

### Throughput

```
Classical: ~750,000 ops/sec
Hybrid:    ~13,000 ops/sec
```

### توصيات الأداء

| حجم البيانات | التوصية |
|-------------|---------|
| < 1000 سطر | Hybrid آمن |
| 1000-10000 سطر | Classical للأداء |
| > 10000 سطر | Classical + استثناء الحقول غير الحساسة |

---

## ملخص

```csharp
// 1. أضف السمات للكيانات
[EncryptedTable]
public class MyEntity { ... }

// 2. فعّل التشفير في DbContext
options.UseSqlite("...")
       .UseEntityCryptClassical("my-key");

// 3. استخدم كالمعتاد!
db.MyEntities.Add(entity);
await db.SaveChangesAsync();
```

**هذا كل شيء! التشفير شفاف تماماً 🎉**

---

<div align="center">

**🔐 EntityCrypt**

Transparent Encryption for Entity Framework Core

.NET 10 | ML-KEM (FIPS 203) | AES-256

</div>
