# ⚠️ تعطيل التشفير المؤقت - حل سريع

## 🔴 المشكلة الحالية:

```
Failed to encrypt User.UserName
↓
PlatformNotSupportedException in HierarchicalEncryptionManager
↓
ExecutionEnvironment.Detect() uses Environment.UserInteractive
↓
Environment.UserInteractive is NOT supported in WebAssembly!
```

---

## ✅ الحل السريع (مؤقت):

### الخيار 1: تعطيل التشفير حتى إصلاح EntityCrypt.Core

```csharp
// في Program.cs
builder.Services.AddDbContext<ApplicationDbContext>(options =>
{
    options.UseSqlite("Data Source=wasmapp.db")  // ✅ بدون تشفير
           .EnableSensitiveDataLogging(false)
           .EnableDetailedErrors(false)
           .UseQueryTrackingBehavior(QueryTrackingBehavior.NoTrackingWithIdentityResolution);
}, ServiceLifetime.Scoped);

// ✅ إزالة [EncryptedTable] من Models
// public class User  // ✅ بدون تشفير مؤقتاً
```

### الخيار 2: إصلاح EntityCrypt.Core (الحل الدائم)

في `EntityCrypt.Core/Models/EncryptionLog.cs`:

```csharp
public static ExecutionEnvironment Detect()
{
    var isWasm = OperatingSystem.IsBrowser();
    var isLinux = OperatingSystem.IsLinux();
    var isWindows = OperatingSystem.IsWindows();
    
    // ✅ إصلاح: معالجة آمنة لـ Environment.UserInteractive
    bool isDormant = isWasm;  // WASM دائماً dormant
    
    if (!isWasm)
    {
        try
        {
            isDormant = !Environment.UserInteractive;
        }
        catch (PlatformNotSupportedException)
        {
            isDormant = true;  // افتراضياً dormant
        }
    }

    return new ExecutionEnvironment
    {
        Platform = isWasm ? "Browser-WASM" 
                  : isLinux ? "Linux" 
                  : isWindows ? "Windows" 
                  : "Unknown",
        Runtime = Environment.Version.ToString(),
        IsWasm = isWasm,
        IsLinux = isLinux,
        IsWindows = isWindows,
        IsDormant = isDormant  // ✅ آمن في WASM
    };
}
```

---

## 🚀 تنفيذ الحل السريع (الخيار 1):

### 1. تعديل Program.cs

```powershell
# افتح Program.cs
code "WasmMvcRuntime.Data\WasmMvcRuntime.Client\Program.cs"
```

**أزل:**
```csharp
.UseEntityCrypt(encryption => encryption
    .WithMasterKey("...")
    .WithDefaultLevel(EncryptionLevel.Classical)
)
```

**استبدل بـ:**
```csharp
// ⚠️ التشفير معطّل مؤقتاً - EntityCrypt.Core needs WASM fix
```

### 2. إزالة Encryption Attributes

```csharp
// WasmMvcRuntime.Identity/Models/IdentityModels.cs

// ❌ أزل هذا:
// [EncryptedTable(DefaultLevel = EncryptionLevel.Classical)]
public class User
{
    // ❌ أزل [Encrypted]
    public string UserName { get; set; }
    
    // ❌ أزل [Encrypted]
    public string Email { get; set; }
    
    // ... إلخ
}
```

### 3. Build & Run

```powershell
dotnet build
dotnet run --project WasmMvcRuntime.Data\WasmMvcRuntime.Client
```

---

## 📊 المقارنة:

| الحل | الوقت | الأمان | التعقيد |
|-----|------|--------|---------|
| **الخيار 1** (تعطيل التشفير) | ⚡ 5 دقائق | ⚠️ بدون تشفير | ✅ بسيط |
| **الخيار 2** (إصلاح EntityCrypt.Core) | ⏰ 30 دقيقة | ✅ مشفر بالكامل | ⚙️ متوسط |

---

## 🔧 الخيار 2: إصلاح EntityCrypt.Core

### خطوات التنفيذ:

#### 1. تحرير EncryptionLog.cs

```powershell
# افتح الملف
notepad "X:\source\repos\Matryoshka\src\EntityCrypt.Core\Models\EncryptionLog.cs"
```

#### 2. استبدل `Detect()` method:

**القديم (غير آمن):**
```csharp
IsDormant = !Environment.UserInteractive || isWasm
```

**الجديد (آمن):**
```csharp
IsDormant = isWasm || GetUserInteractiveSafe()

// أضف method helper:
private static bool GetUserInteractiveSafe()
{
    try
    {
        return !Environment.UserInteractive;
    }
    catch (PlatformNotSupportedException)
    {
        return true;  // في WASM، افترض dormant
    }
}
```

#### 3. Build EntityCrypt.Core

```powershell
cd "X:\source\repos\Matryoshka\src\EntityCrypt.Core"
dotnet build
```

#### 4. Build WasmMvcRuntime

```powershell
cd "X:\source\repos\Matryoshka"
dotnet build
```

---

## ✅ التوصية:

### للتشغيل الفوري: **الخيار 1** (تعطيل التشفير)
- سريع
- يعمل فوراً
- يمكنك تسجيل الدخول والاختبار

### للإنتاج: **الخيار 2** (إصلاح EntityCrypt.Core)
- آمن
- تشفير كامل
- حل دائم

---

## 🎯 الخطوة التالية:

اختر الحل المناسب:

```powershell
# الخيار 1: تعطيل التشفير (سريع)
Write-Host "Disabling encryption temporarily..." -ForegroundColor Yellow

# الخيار 2: إصلاح EntityCrypt.Core (دائم)
Write-Host "Fixing EntityCrypt.Core for WASM..." -ForegroundColor Green
```

أخبرني أيهما تفضل وسأساعدك في التنفيذ!
