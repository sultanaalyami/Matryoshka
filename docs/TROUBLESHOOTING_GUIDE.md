# 🔧 استكشاف الأخطاء وحلها - Troubleshooting Guide

## 📋 جدول المحتويات

1. [أخطاء البناء (Build Errors)](#أخطاء-البناء)
2. [أخطاء التشغيل (Runtime Errors)](#أخطاء-التشغيل)
3. [مشاكل الأداء (Performance Issues)](#مشاكل-الأداء)
4. [مشاكل VBackend](#مشاكل-vbackend)
5. [مشاكل Merkle Tree](#مشاكل-merkle-tree)

---

## 🛠️ أخطاء البناء

### خطأ 1: `CS0103: The name 'VbeParameters' does not exist`

**الأعراض:**
```
CS0103: The name 'VbeParameters' does not exist in the current context
CS0246: The type or namespace name 'VbeParameters' could not be found
```

**السبب:**
- مشروع `EntityCrypt.EFCore` غير مُضاف كـ reference

**الحل:**

```bash
# الحل 1: إعادة بناء
dotnet clean
dotnet restore
dotnet build

# الحل 2: التحقق من Matryoshka.csproj
# يجب أن يحتوي على:
```

```xml
<ItemGroup>
  <ProjectReference Include="src\EntityCrypt.EFCore\EntityCrypt.EFCore.csproj" />
</ItemGroup>
```

**التحقق:**
```bash
dotnet build --no-incremental
# Should succeed ✅
```

---

### خطأ 2: `CS0234: The type or namespace name 'EFCore' does not exist`

**الأعراض:**
```
CS0234: The type or namespace name 'EFCore' does not exist in the namespace 'EntityCrypt'
```

**السبب:**
- namespace خاطئ في using statements

**الحل:**

```csharp
// ❌ خطأ
using EntityCrypt.Core.Security;

// ✅ صحيح
using EntityCrypt.EFCore.Security;
using EntityCrypt.EFCore.Context;
using EntityCrypt.EFCore.Attributes;
```

---

### خطأ 3: Build Timeout

**الأعراض:**
```
Build timed out after 10 minutes
```

**السبب:**
- بناء بطيء بسبب كاش قديم

**الحل:**

```bash
# حذف كل الملفات المؤقتة
dotnet clean
rm -rf bin obj

# إعادة البناء
dotnet build -c Release --no-incremental
```

---

## ⚠️ أخطاء التشغيل

### خطأ 1: `PlatformNotSupportedException`

**الأعراض:**
```
System.PlatformNotSupportedException: Operation is not supported on this platform.
   at System.Environment.get_UserInteractive()
```

**السبب:**
- محاولة استخدام PQC في WebAssembly

**الحل (تلقائي):**
```csharp
// النظام يتعامل مع هذا تلقائياً
// سيستخدم Classical Encryption كـ fallback

// في AdaptiveEncryptionService.cs:
if (_hybridProvider == null)  // في WASM
{
    return EncryptionLevel.Classical;  // ✅ Fallback
}
```

**الحل (يدوي):**
```csharp
// استخدم VBackend للحصول على PQC
var options = new AdaptiveEncryptionOptions
{
    EnablePqc = false,  // تعطيل في WASM
    EnableMerkleConsensus = true
};
```

---

### خطأ 2: `InvalidOperationException: Merkle Tree not enabled`

**الأعراض:**
```
System.InvalidOperationException: Merkle Tree not enabled. 
Set EnableMerkleConsensus = true in options.
```

**السبب:**
- محاولة استدعاء `RegisterDatabase()` بدون تفعيل Merkle

**الحل:**

```csharp
// ❌ خطأ
var options = new AdaptiveEncryptionOptions
{
    EnableMerkleConsensus = false  // ❌
};
var service = new AdaptiveEncryptionService(options);
service.RegisterDatabase("db");  // ❌ سيفشل

// ✅ صحيح
var options = new AdaptiveEncryptionOptions
{
    EnableMerkleConsensus = true,  // ✅
    VbeParameters = VbeParameters.Kyber512
};
var service = new AdaptiveEncryptionService(options);
service.RegisterDatabase("db");  // ✅ يعمل
```

---

### خطأ 3: `InvalidOperationException: Consensus verification failed`

**الأعراض:**
```
System.InvalidOperationException: Consensus verification failed: Invalid tree structure
```

**السبب:**
- شجرة Merkle فارغة أو تالفة

**الحل:**

```csharp
// التحقق من حالة الشجرة
var consensus = service.LastConsensusCheck;
Console.WriteLine($"Consensus: {consensus?.IsValid}");
Console.WriteLine($"Message: {consensus?.Message}");

// إعادة تسجيل قاعدة البيانات
if (!consensus.IsValid)
{
    service.RegisterDatabase("db-id");
}
```

---

### خطأ 4: `CryptographicException: The input is not a valid Base-64 string`

**الأعراض:**
```
System.Security.Cryptography.CryptographicException: 
The input is not a valid Base-64 string
```

**السبب:**
- بيانات مُشفرة تالفة أو مُعدّلة

**الحل:**

```csharp
// تفعيل Recovery Mode
var options = new AdaptiveEncryptionOptions
{
    EnableRecoveryMode = true,  // ✅ محاولة استرداد البيانات
    TamperThreshold = 3
};

// التحقق من سجل التلاعب
var tampers = service.GetTamperAttempts();
foreach (var (key, count) in tampers)
{
    Console.WriteLine($"Tamper: {key} = {count} attempts");
}
```

---

## 🐌 مشاكل الأداء

### مشكلة 1: تشفير بطيء جداً

**الأعراض:**
```
Encryption taking > 100ms per operation
```

**السبب:**
- RequireConsensusForOperations = true على كل عملية

**الحل:**

```csharp
// للأداء العالي
var options = new AdaptiveEncryptionOptions
{
    EnableMerkleConsensus = true,
    RequireConsensusForOperations = false,  // ✅ Verify مرة واحدة فقط
};

// Verify يدوياً عند الحاجة
var consensus = service.LastConsensusCheck;
if (!consensus.IsValid)
{
    // Handle error
}
```

---

### مشكلة 2: استهلاك عالي للذاكرة

**الأعراض:**
```
Memory usage > 500MB
```

**السبب:**
- Audit logs كثيرة جداً

**الحل:**

```csharp
var options = new AdaptiveEncryptionOptions
{
    MaxAuditLogs = 1000,  // ✅ تقليل من 10000
};

// تنظيف دوري
var logs = service.GetAuditLogs();
if (logs.Count > 500)
{
    // حفظ في ملف وحذف من الذاكرة
    SaveToFile(logs);
    // service will auto-cleanup
}
```

---

### مشكلة 3: Merkle Tree rebuilding بطيء

**الأعراض:**
```
RebuildTree() taking > 5 seconds
```

**السبب:**
- عدد كبير من قواعد البيانات (> 1000)

**الحل:**

```csharp
// استخدم Batching
var databases = new[] { "db1", "db2", "db3", ... };
foreach (var dbId in databases)
{
    service.RegisterDatabase(dbId);
}

// Rebuild مرة واحدة بدلاً من كل مرة
// (يحدث تلقائياً في المُنشئ)
```

---

## 🖥️ مشاكل VBackend

### مشكلة 1: `Error: Cannot find module 'ml-kem'`

**الأعراض:**
```bash
$ npm start
Error: Cannot find module 'ml-kem'
```

**الحل:**

```bash
cd WasmMvcRuntime.Data\VBackend

# إعادة تثبيت
rm -rf node_modules package-lock.json
npm install

# التحقق
npm list ml-kem
# Should show: ml-kem@1.x.x ✅
```

---

### مشكلة 2: Port 5000 مستخدم

**الأعراض:**
```
Error: listen EADDRINUSE: address already in use :::5000
```

**الحل:**

```bash
# Windows
netstat -ano | findstr :5000
taskkill /PID <PID> /F

# Linux/Mac
lsof -i :5000
kill -9 <PID>

# أو غيّر الـ port في server.mjs
const PORT = 5001;  // ✅ استخدم port آخر
```

---

### مشكلة 3: CORS Error في المتصفح

**الأعراض:**
```
Access to fetch at 'http://localhost:5000/api/encrypt' 
has been blocked by CORS policy
```

**الحل:**

```javascript
// في server.mjs
app.use(cors({
  origin: [
    'https://localhost:7158',  // Blazor WASM
    'http://localhost:5123'    // إضافة ports أخرى
  ],
  credentials: true
}));
```

---

### مشكلة 4: VBackend crashes بعد عدة طلبات

**الأعراض:**
```
FATAL ERROR: Reached heap limit
```

**الحل:**

```bash
# زيادة heap size
node --max-old-space-size=4096 server.mjs

# أو في package.json
"scripts": {
  "start": "node --max-old-space-size=4096 server.mjs"
}
```

---

## 🌳 مشاكل Merkle Tree

### مشكلة 1: Genesis Key مختلف في كل مرة

**الأعراض:**
```
Genesis Key: abc123... (Run 1)
Genesis Key: def456... (Run 2)  // ❌ مختلف!
```

**السبب:**
- VbeParameters مختلف

**الحل:**

```csharp
// استخدم نفس VbeParameters دائماً
var vbeParams = VbeParameters.Kyber512;  // ✅ ثابت
var tree1 = new MerkleKeyTree(vbeParams);
var tree2 = new MerkleKeyTree(vbeParams);

var key1 = tree1.GetOrGenerateGenesisKey();
var key2 = tree2.GetOrGenerateGenesisKey();

Assert.Equal(key1, key2);  // ✅ متساوية
```

---

### مشكلة 2: Merkle Proof verification فشل

**الأعراض:**
```
VerifyProof() returned false
```

**السبب:**
- Proof مُعدّل أو Root Hash خاطئ

**الحل:**

```csharp
// التحقق من الـ proof
var proof = dbKey.MerkleProof;
Console.WriteLine($"Leaf Hash: {Convert.ToBase64String(proof.LeafHash)}");
Console.WriteLine($"Root Hash: {Convert.ToBase64String(proof.RootHash)}");
Console.WriteLine($"Path Length: {proof.Path.Count}");

// إعادة بناء الشجرة
var tree = new MerkleKeyTree(VbeParameters.Kyber512);
// re-register all databases
tree.RegisterDatabase("db1");
tree.RegisterDatabase("db2");
// ...

// التحقق من Consensus
var consensus = tree.VerifyConsensus();
Console.WriteLine($"Consensus: {consensus.IsValid}");
```

---

### مشكلة 3: SecurityLevel < 128

**الأعراض:**
```
SecurityLevel: 64-bit  // ❌ ضعيف جداً!
```

**السبب:**
- VbeParameters مخصصة خاطئة

**الحل:**

```csharp
// ❌ لا تستخدم معاملات مخصصة
var custom = new VbeParameters
{
    Dimension = 128,  // ❌ ضعيف
    Modulus = 1000,
    ErrorBound = 5.0
};

// ✅ استخدم المعاملات القياسية
var vbeParams = VbeParameters.Kyber512;  // 128-bit ✅
// أو
var vbeParams = VbeParameters.Kyber768;  // 192-bit ✅
// أو
var vbeParams = VbeParameters.Kyber1024; // 256-bit ✅
```

---

## 📊 أدوات التشخيص

### 1️⃣ فحص حالة النظام

```csharp
public void DiagnoseSystem(AdaptiveEncryptionService service)
{
    Console.WriteLine("═══ System Diagnostics ═══");
    
    // Merkle Tree
    Console.WriteLine($"Merkle Enabled: {service.UseMerkleConsensus}");
    
    // Consensus
    var consensus = service.LastConsensusCheck;
    Console.WriteLine($"Consensus Valid: {consensus?.IsValid}");
    Console.WriteLine($"Security Level: {consensus?.SecurityLevel}-bit");
    Console.WriteLine($"Database Count: {consensus?.DatabaseCount}");
    
    // Tamper Detection
    var tampers = service.GetTamperAttempts();
    Console.WriteLine($"Total Tampers: {tampers.Values.Sum()}");
    
    // Audit Logs
    var logs = service.GetAuditLogs();
    Console.WriteLine($"Total Logs: {logs.Count}");
    var failures = logs.Count(l => !l.Success);
    Console.WriteLine($"Failed Operations: {failures}");
    
    // Adapted Levels
    var levels = service.GetAdaptedLevels();
    Console.WriteLine($"Escalated Keys: {levels.Count}");
}
```

---

### 2️⃣ اختبار الأداء

```csharp
public void BenchmarkSystem()
{
    var sw = System.Diagnostics.Stopwatch.StartNew();
    
    // Test encryption
    var service = new AdaptiveEncryptionService(new()
    {
        EnableMerkleConsensus = true,
        VbeParameters = VbeParameters.Kyber512
    });
    
    service.RegisterDatabase("test-db");
    
    for (int i = 0; i < 1000; i++)
    {
        service.EncryptSmart($"test-{i}", typeof(User), "Name", typeof(string));
    }
    
    sw.Stop();
    Console.WriteLine($"1000 encryptions: {sw.ElapsedMilliseconds}ms");
    Console.WriteLine($"Average: {sw.ElapsedMilliseconds / 1000.0}ms per operation");
}
```

---

### 3️⃣ فحص Merkle Tree

```csharp
public void DiagnoseMerkleTree(MerkleKeyTree tree)
{
    Console.WriteLine("═══ Merkle Tree Diagnostics ═══");
    
    // Parameters
    var vbe = tree.Parameters;
    Console.WriteLine($"Parameters: {vbe}");
    Console.WriteLine($"Security: {vbe.SecurityLevelBits}-bit");
    
    // Genesis Key
    var genesisKey = tree.GetOrGenerateGenesisKey();
    Console.WriteLine($"Genesis Key: {Convert.ToBase64String(genesisKey)[..32]}...");
    
    // Root Hash
    var rootHash = tree.RootHash;
    if (rootHash != null)
    {
        Console.WriteLine($"Root Hash: {Convert.ToBase64String(rootHash)[..32]}...");
    }
    
    // Consensus
    var consensus = tree.VerifyConsensus();
    Console.WriteLine($"Consensus: {consensus.IsValid}");
    Console.WriteLine($"Message: {consensus.Message}");
    Console.WriteLine($"Databases: {consensus.DatabaseCount}");
}
```

---

## 📞 الدعم

إذا لم تحل المشكلة:

1. **راجع الوثائق:**
   - [دليل التكامل](./MERKLE_INTEGRATION.md)
   - [دليل المستخدم](./MERKLE_COMPLETE_GUIDE.md)
   - [دليل التشغيل](./RUNNING_GUIDE.md)

2. **افتح Issue في GitHub:**
   - وصف المشكلة
   - خطوات إعادة الإنتاج
   - Output الكامل
   - بيئة التشغيل (OS, .NET version)

3. **اتصل بالدعم:**
   - Email: support@example.com
   - Discord: [رابط]

---

**🔧 معظم المشاكل لها حلول بسيطة!**
