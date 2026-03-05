# 🔐 دليل التشفير السريع - WasmMvcRuntime

## ✅ تم تفعيل التشفير!

التشفير الشفاف الآن نشط على جميع بيانات Identity.

---

## 🚀 كيفية الاستخدام:

### 1. حذف قاعدة البيانات القديمة (مرة واحدة فقط)
```powershell
# في Terminal أو PowerShell
Remove-Item "wasmapp.db" -ErrorAction SilentlyContinue
Remove-Item "wasmapp.db-shm" -ErrorAction SilentlyContinue
Remove-Item "wasmapp.db-wal" -ErrorAction SilentlyContinue
```

### 2. تشغيل التطبيق
```powershell
dotnet run --project WasmMvcRuntime.Data\WasmMvcRuntime.Client
```

أو اضغط **F5** في Visual Studio.

### 3. تسجيل الدخول
- **Username:** `admin`
- **Password:** `Admin@123`

---

## 🔍 التحقق من التشفير:

### في Console المتصفح (F12):
```javascript
🔐 [EntityCrypt] Encryption enabled - Level: Classical
⚠️ [EntityCrypt] PQC disabled in WebAssembly environment
[DB] ✅ Admin password verified successfully
```

### في قاعدة البيانات:
افتح `encrypted_wasmapp.db` بأي SQLite viewer:

**قبل التشفير:**
```sql
SELECT * FROM Users;
-- UserName: admin
-- Email: admin@wasmapp.com
-- FirstName: مدير
```

**بعد التشفير:**
```sql
SELECT * FROM Users;
-- UserName: 1:dGVzdEHHc2g=:U2FsdGVkX1+vupppZksvRf5pq5g5XjFRlipRkwB0K1Y=
-- Email: 1:ABC123DEF=:U2FsdGVkX1+12mpEynIAKJiRFsAuxDmXQhUhPW5n32I=
-- FirstName: 1:GHI789JKL=:U2FsdGVkX1+xDQMhMGqaJObBhXiLqGpqgYgTxKcV8hU=
```

---

## 📊 البيانات المشفرة:

| الحقل | مشفر؟ | السبب |
|------|------|-------|
| `UserName` | ✅ | حماية الهوية |
| `Email` | ✅ | حماية البريد |
| `PasswordHash` | ✅ | حماية مضاعفة |
| `FirstName`, `LastName` | ✅ | بيانات شخصية |
| `CreatedAt`, `UpdatedAt` | ✅ | سجلات وقتية |
| `PhoneNumber` | ✅ | بيانات اتصال |
| `LockoutEnd` | ✅ | معلومات أمنية |
| `Id` | ❌ | Primary Key |
| `IsActive`, `EmailConfirmed` | ❌ | Boolean flags |
| `SecurityStamp` | ❌ | لا يحتوي بيانات حساسة |

---

## 🛠️ إعدادات التشفير الحالية:

```csharp
.UseEntityCrypt(encryption => encryption
    .WithMasterKey("WasmMvcRuntime-2025-SecretKey-ChangeInProduction!")
    .WithDefaultLevel(EncryptionLevel.Classical)  // AES-256-CBC
    .PreserveRelationships()  // FK غير مشفر
    .EncryptTableNames(false)  // أسماء جداول واضحة
    .EncryptFieldNames(false)  // أسماء أعمدة واضحة
)
```

---

## ⚙️ تخصيص الإعدادات:

### تغيير المفتاح (موصى به في Production):
```csharp
.WithMasterKey(Environment.GetEnvironmentVariable("ENCRYPTION_KEY") ?? "fallback-key")
```

### تشفير أسماء Schema:
```csharp
.EncryptTableNames(true)   // Users → tbl_8f3d2a1b
.EncryptFieldNames(true)   // UserName → fld_20ea873e
```

### ⚠️ ملاحظة مهمة: قيود WebAssembly
```csharp
// ❌ لا تستخدم Hybrid أو PostQuantum في WASM
.WithDefaultLevel(EncryptionLevel.Hybrid)     // ❌ سيفشل!
.WithDefaultLevel(EncryptionLevel.PostQuantum) // ❌ سيفشل!

// ✅ استخدم Classical فقط في WebAssembly
.WithDefaultLevel(EncryptionLevel.Classical)   // ✅ يعمل بشكل ممتاز
```

**السبب:**
- ML-KEM (Post-Quantum Crypto) يتطلب `System.Security.Cryptography.MlKem`
- هذه API **غير متوفرة في المتصفح**
- Classical (AES-256) **كافٍ تماماً** وآمن جداً

**للمزيد:** راجع [WASM_ENCRYPTION_LIMITATIONS.md](WASM_ENCRYPTION_LIMITATIONS.md)

---

## 🐛 استكشاف الأخطاء:

### مشكلة: لا يمكن تسجيل الدخول
**الحل:**
1. اذهب إلى `/account/login`
2. اضغط زر **"🔧 إعادة تعيين admin"**
3. سجّل الدخول بـ `admin` / `Admin@123`

### مشكلة: PlatformNotSupported
**السبب:** محاولة استخدام PQC في WebAssembly
**الحل:** تم إصلاحه تلقائياً - PQC يُعطّل في WASM

### مشكلة: قاعدة بيانات قديمة
**الحل:** احذف `wasmapp.db` القديمة واستخدم `encrypted_wasmapp.db` الجديدة

---

## 📋 الملفات المعدّلة:

```
✅ WasmMvcRuntime.Client/Program.cs
   → تفعيل UseEntityCrypt

✅ WasmMvcRuntime.Identity/Models/IdentityModels.cs
   → إضافة [EncryptedTable] و [Encrypted]

✅ WasmMvcRuntime.Identity/WasmMvcRuntime.Identity.csproj
   → إضافة مرجع EntityCrypt.EFCore

✅ EntityCrypt.EFCore/Context/AdaptiveEncryptionService.cs
   → تعطيل PQC في WebAssembly

✅ WasmMvcRuntime.Client/WasmMvcRuntime.Client.csproj
   → إضافة مرجع EntityCrypt.EFCore
```

---

## 🎯 الخطوات التالية:

### 1. تشغيل التطبيق
```powershell
dotnet run --project WasmMvcRuntime.Data\WasmMvcRuntime.Client
```

### 2. افتح Console (F12)
راقب الرسائل:
```
🔐 [EntityCrypt] Encryption enabled - Level: Classical
⚠️ [EntityCrypt] PQC disabled in WebAssembly environment
[DB] ✅ Database ready
```

### 3. سجّل الدخول
- Username: `admin`
- Password: `Admin@123`

### 4. افتح Database Inspector
```powershell
# في Terminal آخر
sqlite3 encrypted_wasmapp.db
```

```sql
SELECT UserName, Email, FirstName FROM Users LIMIT 1;
```

سترى البيانات **مشفرة** في قاعدة البيانات!

---

## 🎉 النتيجة:

```
✅ Build: Successful
✅ التشفير: مُفعّل
✅ قاعدة البيانات: encrypted_wasmapp.db
✅ الأداء: Classical (سريع)
✅ التوافق: WASM-ready
✅ الأمان: AES-256-CBC
```

**🔐 كل بياناتك الآن محمية بتشفير شفاف!**
