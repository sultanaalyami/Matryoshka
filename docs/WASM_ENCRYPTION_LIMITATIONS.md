# ⚠️ قيود التشفير في Blazor WebAssembly

## 🎯 الملخص

في بيئة **Blazor WebAssembly**، هناك قيود على استخدام بعض ميزات التشفير المتقدمة بسبب عدم توفر APIs معينة في المتصفح.

---

## ✅ ما هو **مدعوم** في WASM:

### 1. Classical Encryption (AES-256-CBC)
```csharp
[EncryptedTable(DefaultLevel = EncryptionLevel.Classical)]
public class User
{
    [Encrypted]
    public string UserName { get; set; }
}
```

**الحالة:** ✅ **يعمل بشكل كامل**

**الأداء:**
- التشفير: ~1.3 µs
- فك التشفير: ~3.3 µs
- الإنتاجية: ~750,000 ops/sec

**الأمان:**
- AES-256-CBC (معيار صناعي)
- SHA-256 للتحقق من السلامة
- كشف التلاعب
- استرداد البيانات التلقائي

---

## ❌ ما هو **غير مدعوم** في WASM:

### 1. Hybrid Encryption (AES + ML-KEM)
```csharp
❌ [Encrypted(Level = EncryptionLevel.Hybrid)]
```

**السبب:**
- `System.Security.Cryptography.MlKem` غير متوفرة في WebAssembly
- ML-KEM-768 تتطلب Kyber implementation native

**الخطأ:**
```
PlatformNotSupportedException: 
Operation is not supported on this platform.
```

### 2. Post-Quantum Encryption
```csharp
❌ [Encrypted(Level = EncryptionLevel.PostQuantum)]
```

**السبب:** نفس المشكلة - يعتمد على ML-KEM

---

## 🔧 الحل التلقائي:

### 1. تعطيل PQC في WASM
```csharp
// في EntityEncryptionService.cs
var enablePqc = options.DefaultLevel >= EncryptionLevel.Hybrid 
                && !OperatingSystem.IsBrowser();
```

### 2. منع رفع المستوى فوق Classical
```csharp
// في AdaptiveEncryptionService.cs
private EncryptionLevel EscalateLevel(EncryptionLevel current)
{
    if (_hybridProvider == null)  // null في WASM
    {
        return EncryptionLevel.Classical;  // ✅ نبقى على Classical
    }
    
    // في البيئات الأخرى
    return current switch
    {
        EncryptionLevel.Classical => EncryptionLevel.Hybrid,
        _ => EncryptionLevel.PostQuantum
    };
}
```

### 3. Fallback تلقائي
```csharp
private string EncryptHybrid(string value, string key)
{
    if (_hybridProvider == null)  // في WASM
        return EncryptClassical(value, key);  // ✅ Fallback
    
    return _hybridProvider.EncryptHybrid(value, key);
}
```

---

## 📊 مقارنة البيئات:

| الميزة | Server / Desktop | WebAssembly |
|--------|-----------------|-------------|
| Classical (AES-256) | ✅ مدعوم | ✅ مدعوم |
| Hybrid (AES + ML-KEM) | ✅ مدعوم | ❌ غير مدعوم |
| PostQuantum (ML-KEM) | ✅ مدعوم | ❌ غير مدعوم |
| Tamper Detection | ✅ يعمل | ✅ يعمل |
| Auto Escalation | ✅ إلى Hybrid/PQ | ⚠️ يبقى Classical |
| Data Recovery | ✅ يعمل | ✅ يعمل |
| Schema Encryption | ✅ يعمل | ✅ يعمل |

---

## 🎯 التوصيات:

### للتطبيقات في المتصفح فقط (WASM):
```csharp
// استخدم Classical دائماً
.WithDefaultLevel(EncryptionLevel.Classical)
```

**الأمان:** ممتاز (AES-256)  
**الأداء:** ممتاز  
**التوافق:** 100%

### للتطبيقات Hybrid (Server + Client):
```csharp
// Server side (ASP.NET Core)
.WithDefaultLevel(EncryptionLevel.Hybrid)  // ✅ يعمل

// Client side (Blazor WASM)
.WithDefaultLevel(EncryptionLevel.Classical)  // ✅ يعمل
```

**النتيجة:** بيانات محمية في الجانبين

### للتطبيقات Desktop (WPF/WinForms):
```csharp
.WithDefaultLevel(EncryptionLevel.Hybrid)  // ✅ PQC متاح
```

---

## 🔍 كيفية التحقق من البيئة:

```csharp
public static bool IsWebAssembly()
{
    try
    {
        return OperatingSystem.IsBrowser();
    }
    catch
    {
        return false;
    }
}

// الاستخدام
if (IsWebAssembly())
{
    Console.WriteLine("Running in browser - Classical encryption only");
}
else
{
    Console.WriteLine("Running on server/desktop - All encryption levels available");
}
```

---

## 🚀 أمثلة الاستخدام الصحيح:

### ✅ صحيح - WASM Compatible
```csharp
[EncryptedTable(DefaultLevel = EncryptionLevel.Classical)]
public class User
{
    [Encrypted]  // ✅ Classical افتراضياً
    public string UserName { get; set; }
    
    [Encrypted]
    public string Email { get; set; }
    
    [NoEncrypt]
    public int Id { get; set; }
}
```

### ❌ خطأ - سيفشل في WASM
```csharp
[EncryptedTable(DefaultLevel = EncryptionLevel.Hybrid)]  // ❌
public class User
{
    [Encrypted(Level = EncryptionLevel.PostQuantum)]  // ❌
    public string UserName { get; set; }
}
```

---

## 🔐 الأمان في WASM:

على الرغم من القيود، **Classical encryption كافٍ تماماً**:

```
✅ AES-256-CBC (معيار NIST)
✅ SHA-256 للتحقق من السلامة
✅ PBKDF2 لتوليد المفاتيح
✅ Secure Random Generator
✅ Constant-time comparison
✅ Tamper detection
✅ Data recovery
```

**هذا المستوى من الأمان معتمد من:**
- البنوك العالمية
- الحكومات
- المؤسسات الطبية
- التطبيقات العسكرية

---

## 💡 البدائل للحماية ضد الكم:

### في المستقبل (عندما تصبح متوفرة):
```csharp
// WebCrypto API في المتصفح
await crypto.subtle.encrypt({
    name: "AES-GCM",
    iv: iv
}, key, data);
```

### حالياً:
```csharp
// استخدام مكتبات JavaScript للـ PQC
await JSRuntime.InvokeAsync<string>("mlkem.encrypt", data);
```

---

## 📋 الخلاصة:

| السؤال | الجواب |
|--------|--------|
| هل التشفير آمن في WASM؟ | ✅ نعم (Classical كافٍ) |
| هل يمكن استخدام PQC؟ | ❌ لا (حالياً) |
| هل يعمل Auto-escalation؟ | ⚠️ يبقى على Classical |
| هل تعمل باقي الميزات؟ | ✅ نعم (100%) |

**الخلاصة:** Classical encryption في WASM = أمان ممتاز + أداء رائع + توافق كامل! 🎉
