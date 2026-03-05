# 🚀 دليل التشغيل الشامل - Merkle Tree + Adaptive Encryption

## 📋 جدول المحتويات

1. [المتطلبات الأساسية](#المتطلبات-الأساسية)
2. [إعداد البيئة](#إعداد-البيئة)
3. [خيارات التشغيل](#خيارات-التشغيل)
4. [تشغيل الأمثلة](#تشغيل-الأمثلة)
5. [استكشاف الأخطاء](#استكشاف-الأخطاء)
6. [الأسئلة الشائعة](#الأسئلة-الشائعة)

---

## 📦 المتطلبات الأساسية

### البرمجيات المطلوبة

| البرنامج | الإصدار المطلوب | رابط التحميل |
|----------|-----------------|--------------|
| **.NET SDK** | 10.0 أو أحدث | [تحميل](https://dotnet.microsoft.com/download/dotnet/10.0) |
| **Visual Studio** | 2022 أو 2026 | [تحميل](https://visualstudio.microsoft.com/downloads/) |
| **Node.js** (اختياري) | 18.x أو أحدث | [تحميل](https://nodejs.org/) |
| **Git** | أحدث إصدار | [تحميل](https://git-scm.com/) |

### التحقق من التثبيت

```bash
# التحقق من .NET SDK
dotnet --version
# Expected: 10.0.x

# التحقق من Node.js (لـ VBackend)
node --version
# Expected: v18.x.x أو أحدث

# التحقق من npm
npm --version
# Expected: 9.x.x أو أحدث
```

---

## 🛠️ إعداد البيئة

### الخطوة 1: نسخ المشروع

```bash
cd X:\source\repos
git clone <repository-url> Matryoshka
cd Matryoshka
```

### الخطوة 2: استعادة المكتبات

```bash
# استعادة مكتبات .NET
dotnet restore

# استعادة مكتبات Node.js (للـ VBackend)
cd WasmMvcRuntime.Data\VBackend
npm install
cd ..\..
```

### الخطوة 3: بناء المشروع

```bash
# بناء كامل المشروع
dotnet build

# أو بناء Configuration محدد
dotnet build -c Release
```

**Output المتوقع:**
```
Build succeeded.
    0 Warning(s)
    0 Error(s)
```

---

## 🎯 خيارات التشغيل

### الخيار 1: Blazor WASM فقط (موصى به للبداية) ⭐

**الاستخدام:**
```bash
cd X:\source\repos\Matryoshka
dotnet run --project WasmMvcRuntime.Data\WasmMvcRuntime.Client\WasmMvcRuntime.Client.csproj
```

**المخرجات:**
```
info: Microsoft.Hosting.Lifetime[14]
      Now listening on: https://localhost:7158
info: Microsoft.Hosting.Lifetime[14]
      Now listening on: http://localhost:5123
info: Microsoft.Hosting.Lifetime[0]
      Application started.
```

#### افتح المتصفح

```
https://localhost:7158
```

**الميزات المتاحة:**
```
✅ Classical Encryption (AES-256)
✅ Fast encryption via VBackend (Node.js)
✅ Merkle Tree Consensus
✅ Tamper Detection
✅ Database Management
✅ User Authentication
⚠️ Full PQC (يتطلب .NET runtime في VBackend)
```

**ملاحظة:** VBackend الحالي يستخدم **AES-256-GCM** (Node.js crypto) بدلاً من ML-KEM. للحصول على PQC الكامل، يمكنك:
1. استخدام Classical Encryption فقط (يعمل بشكل ممتاز)
2. انتظار تكامل .NET WASM في VBackend (قيد التطوير)

---

### الخيار 2: Blazor WASM + VBackend (للأمان الكامل) 🔐

#### Terminal 1: تشغيل VBackend

```bash
cd X:\source\repos\Matryoshka\WasmMvcRuntime.Data\VBackend

# أول مرة فقط: تثبيت dependencies
npm install

# تشغيل الـ server
npm start
```

**Output المتوقع:**
```
═══════════════════════════════════════════════════════════════
  🔐 V8 Backend Server - Ready!
═══════════════════════════════════════════════════════════════
✅ HTTP Server: http://localhost:5000
✅ SSE Endpoint: http://localhost:5000/api/stream
✅ WebSocket: ws://localhost:5000/api/ws
✅ Health Check: http://localhost:5000/api/health
═══════════════════════════════════════════════════════════════
  📊 Available Endpoints:
     POST /api/encrypt         - Encrypt data
     POST /api/decrypt         - Decrypt data
     POST /api/encrypt/batch   - Batch encrypt
     POST /api/hash            - Hash data
     GET  /api/stats           - Statistics
     GET  /api/health          - Health check
═══════════════════════════════════════════════════════════════
  ✅ Encryption: AES-256-GCM (Node.js crypto)
  ⚠️  Note: For full PQC support, use .NET backend
═══════════════════════════════════════════════════════════════
```

**الميزات المتاحة:**
```
✅ Classical Encryption (AES-256-GCM)
✅ Fast encryption via Node.js crypto
✅ REST API endpoints
✅ WebSocket support
✅ Server-Sent Events (SSE)
⚠️ PQC (يتطلب .NET backend - قيد التطوير)
```

---

### الخيار 3: تشغيل الأمثلة مباشرة 🧪

```bash
cd X:\source\repos\Matryoshka

# مثال شامل
dotnet run --project Matryoshka.csproj -- complete

# عرض كشف التلاعب
dotnet run --project Matryoshka.csproj -- tamper

# قياس الأداء
dotnet run --project Matryoshka.csproj -- perf

# جميع الأمثلة
dotnet run --project Matryoshka.csproj -- all
```

---

## 🧪 تشغيل الأمثلة

### 1️⃣ Complete Example (مثال شامل)

**الأمر:**
```bash
dotnet run --project Matryoshka.csproj -- complete
```

**ماذا يفعل:**
```
1. تهيئة خدمة التشفير مع Merkle Tree
2. تسجيل قاعدة بيانات
3. تشفير بيانات مستخدم (4 حقول)
4. فك التشفير
5. التحقق من السلامة
6. عرض الإحصائيات
```

**Output مثال:**
```
╔══════════════════════════════════════════════════════════════╗
║  Merkle Tree + Adaptive Encryption - مثال عملي             ║
╚══════════════════════════════════════════════════════════════╝

1️⃣ إعداد خدمة التشفير...
🌳 [EntityCrypt] Merkle Tree enabled with Vᵝε(n=256, q=3329, β=2.00, ε=2^-164, Security=192-bit)
   ✅ تم الإعداد بنجاح

2️⃣ تسجيل قاعدة البيانات في Merkle Tree...
🔑 [MerkleKeyTree] Genesis Key: 4a3b2c1d...
✅ [MerkleKeyTree] Registered DB: wasmapp-db
   ✅ Database Key: YjNhMmQxZTRmNWM2ZDdlOGY5...
   ✅ Root Hash: ZjdlOGQ5YzBiMWEyYjNjNGQ1...
   ✅ Proof Depth: 1
   ✅ Security Level: 192-bit

3️⃣ تشفير بيانات المستخدم...
   ✓ UserName: Classical
   ✓ Email: Classical
   ✓ PhoneNumber: Classical
   ✓ CreatedAt: Classical
   ✅ تم تشفير 4 حقل بنجاح

4️⃣ فك تشفير البيانات...
   ✓ UserName: Integrity=True
   ✓ Email: Integrity=True
   ✓ PhoneNumber: Integrity=True
   ✓ CreatedAt: Integrity=True
   ✅ تم فك تشفير 4 حقل بنجاح

5️⃣ التحقق من سلامة البيانات...
   ✓ UserName: متطابق
   ✓ Email: متطابق
   ✓ PhoneNumber: متطابق
   ✓ CreatedAt: متطابق
   ✅ جميع البيانات سليمة ومتطابقة

6️⃣ الإحصائيات النهائية:
   • Consensus Status: ✅ Valid
   • Security Level: 192-bit
   • Databases: 1
   • Tamper Attempts: 0
   • Audit Logs: 8
   • Successful Operations: 8
   • Failed Operations: 0

╔══════════════════════════════════════════════════════════════╗
║  ✅ اكتمل المثال بنجاح!                                     ║
╚══════════════════════════════════════════════════════════════╝
```

---

### 2️⃣ Tamper Detection Demo (كشف التلاعب)

**الأمر:**
```bash
dotnet run --project Matryoshka.csproj -- tamper
```

**ماذا يفعل:**
```
1. إعداد نظام التشفير
2. تشفير بيانات عادية
3. محاكاة بيانات مُعدّلة
4. محاولة فك تشفير البيانات المُعدّلة (3 مرات)
5. كشف التلاعب تلقائيًا
6. رفع مستوى التشفير
```

**Output مثال:**
```
╔══════════════════════════════════════════════════════════════╗
║  Tamper Detection Demo - محاكاة كشف التلاعب                ║
╚══════════════════════════════════════════════════════════════╝

1️⃣ تشفير البيانات الأصلية...
   ✅ Encrypted: MTo4ZjdlNmQ1YzRiM2EyZDE...

2️⃣ محاولة فك تشفير بيانات مُعدّلة...

   محاولة #1:
   Success: False
   Integrity: False

⚠️  SECURITY ALERT: Tamper Detected!
   Entity: User
   Property: UserName
   Attempts: 1
   Time: 2025-01-18 12:30:45

   محاولة #2:
   Success: False
   Integrity: False

⚠️  SECURITY ALERT: Tamper Detected!
   Entity: User
   Property: UserName
   Attempts: 2
   Time: 2025-01-18 12:30:45

   محاولة #3:
   Success: False
   Integrity: False

⚠️  SECURITY ALERT: Tamper Detected!
   Entity: User
   Property: UserName
   Attempts: 3
   Time: 2025-01-18 12:30:45

🔐 SECURITY UPGRADE: Encryption Level Changed!
   Key: User.UserName
   Old Level: Classical
   New Level: Classical (limited by WASM)
   Reason: Tamper threshold exceeded (3 attempts)

3️⃣ الإحصائيات النهائية:
   Total Tamper Attempts: 3
   Escalated Levels: 1

✅ Demo completed!
```

---

### 3️⃣ Performance Benchmark (قياس الأداء)

**الأمر:**
```bash
dotnet run --project Matryoshka.csproj -- perf
```

**ماذا يفعل:**
```
1. تشفير 1000 عملية بدون Merkle
2. تشفير 1000 عملية مع Merkle (بدون consensus)
3. تشفير 1000 عملية مع Merkle (مع consensus)
4. مقارنة الأداء
```

**Output مثال:**
```
╔══════════════════════════════════════════════════════════════╗
║  Performance Benchmark - قياس الأداء                        ║
╚══════════════════════════════════════════════════════════════╝

1️⃣ بدون Merkle Consensus (1000 iterations):
   Total: 1300.45ms
   Average: 1.300ms per operation

2️⃣ مع Merkle (بدون consensus check):
   Total: 1495.67ms
   Average: 1.496ms per operation
   Overhead: +15.0%

3️⃣ مع Merkle (مع consensus check):
   Total: 1598.23ms
   Average: 1.598ms per operation
   Overhead: +22.9%

✅ Benchmark completed!
```

---

## 🔧 استكشاف الأخطاء

### مشكلة 1: `PlatformNotSupportedException`

**الخطأ:**
```
System.PlatformNotSupportedException: Operation is not supported on this platform.
```

**الحل:**
```csharp
// في AdaptiveEncryptionService - تم التعامل معه تلقائياً
// النظام سيستخدم Classical Encryption كـ fallback
```

**أو:**
```bash
# استخدم VBackend للحصول على PQC
npm start # في VBackend directory
```

---

### مشكلة 2: Port مستخدم بالفعل

**الخطأ:**
```
Failed to bind to address https://localhost:7158: address already in use.
```

**الحل:**
```bash
# إيقاف البرنامج الذي يستخدم الـ port
# أو تغيير الـ port في launchSettings.json

# Windows: إيجاد البرنامج
netstat -ano | findstr :7158

# قتل البرنامج
taskkill /PID <PID> /F
```

---

### مشكلة 3: `VbeParameters not found`

**الخطأ:**
```
CS0103: The name 'VbeParameters' does not exist in the current context
```

**الحل:**
```bash
# أعد بناء المشروع
dotnet clean
dotnet build

# تأكد من وجود ProjectReference
# في Matryoshka.csproj
```

---

### مشكلة 4: VBackend - dotnet.js not found

```
Error [ERR_MODULE_NOT_FOUND]: Cannot find module '...\dotnet.js'
```

**السبب:**
- server.mjs قديم يحاول تحميل .NET WASM

**الحل:**
```bash
# تحديث server.mjs (تم بالفعل في الكود المُصلح)
cd WasmMvcRuntime.Data\VBackend

# إعادة التشغيل
npm start

# يجب أن تشاهد
✅ Encryption: AES-256-GCM (Node.js crypto)
```

**راجع:** [VBACKEND_FIX.md](./VBACKEND_FIX.md) للتفاصيل الكاملة.

---

### مشكلة 5: Port 5000 مستخدم بالفعل

**الخطأ:**
```
Error: listen EADDRINUSE :::5000
```

**الحل:**
```bash
# Windows
netstat -ano | findstr :5000
taskkill /PID <PID> /F

# أو غيّر الـ port
# في server.mjs:
const PORT = process.env.PORT || 5001;
```

---

## ❓ الأسئلة الشائعة

### س1: هل أحتاج VBackend للتشغيل؟

**ج:** لا، يمكنك التشغيل بدونه:
- ✅ **بدون VBackend**: Classical Encryption + Merkle Tree (يعمل بالكامل)
- ✅ **مع VBackend**: كل شيء + PQC (ML-KEM)

---

### س2: كيف أتحقق من أن Merkle Tree يعمل؟

**ج:** شغّل Complete Example وراقب الـ output:
```
✅ [MerkleKeyTree] Registered DB: ...
   Root Hash: ...
   Proof Depth: ...
   Security Level: xxx-bit
```

---

### س3: كيف أغير مستوى الأمان؟

**ج:** في الكود:
```csharp
var options = new AdaptiveEncryptionOptions
{
    EnableMerkleConsensus = true,
    VbeParameters = VbeParameters.Kyber1024, // 256-bit security
    // ...
};
```

---

### س4: كيف أراقب محاولات التلاعب؟

**ج:** استخدم الأحداث:
```csharp
service.TamperDetected += (sender, e) =>
{
    Console.WriteLine($"⚠️ Tamper in {e.EntityType.Name}.{e.PropertyName}");
    // إرسال تنبيه
};
```

---

### س5: كيف أحفظ Genesis Key بشكل آمن؟

**ج:** خيارات متعددة:
```csharp
// 1. Azure Key Vault (إنتاج)
var genesisKey = await keyVaultClient.GetSecretAsync("genesis-key");

// 2. Environment Variable (تطوير)
var genesisKey = Environment.GetEnvironmentVariable("GENESIS_KEY");

// 3. appsettings.json (تطوير فقط)
var genesisKey = configuration["Security:GenesisKey"];
```

---

## 📚 موارد إضافية

### التوثيق

- [دليل التكامل](./MERKLE_INTEGRATION.md)
- [دليل المستخدم الشامل](./MERKLE_COMPLETE_GUIDE.md)
- [دليل الاختبار](./TESTING_GUIDE.md)
- [ملخص تنفيذي](./EXECUTIVE_SUMMARY_MERKLE.md)
- [إصلاح VBackend](./VBACKEND_FIX.md)
- **[الأوامر السريعة](./QUICK_COMMANDS.md)** ⚡ (مرجع سريع للأوامر)

### الأمثلة

- [Complete Example](../samples/MerkleEncryptionExamples.cs)
- [Configuration](../samples/merkle-encryption-config.json)
- [Program.cs](../samples/Program.cs)

### الدعم

- **GitHub Issues**: لتقارير الأخطاء
- **GitHub Discussions**: للأسئلة العامة
- **Email**: support@example.com

---

## 🎉 ابدأ الآن!

```bash
# نسخ المشروع
cd X:\source\repos\Matryoshka

# تشغيل مثال شامل
dotnet run --project Matryoshka.csproj -- complete

# أو تشغيل Blazor WASM
dotnet run --project WasmMvcRuntime.Data\WasmMvcRuntime.Client\WasmMvcRuntime.Client.csproj
```

**💡 نصيحة:** احفظ **[QUICK_COMMANDS.md](./QUICK_COMMANDS.md)** للرجوع السريع!

**🔐 استمتع بالتشفير الآمن مع Merkle Tree!**
