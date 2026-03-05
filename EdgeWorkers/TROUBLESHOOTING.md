# 🔧 استكشاف الأخطاء وإصلاحها - EdgeWorkers

## ⚠️ المشكلة الأكثر شيوعاً: Gateway API غير مشغل

### الأعراض
```bash
Testing Gateway Health (via Edge)... ❌ FAILED (HTTP 500)
Error: internal error; reference = 0boq08ini8jhohsnui2n6c8f
```

### الحل ✅
**Gateway.API يجب أن يعمل قبل EdgeWorkers!**

```powershell
# Terminal 1: شغل Gateway أولاً
cd X:\source\repos\Matryoshka\WasmMvcRuntime.Data\Gateway.API
dotnet run

# انتظر حتى ترى:
# Now listening on: https://localhost:5001

# Terminal 2: الآن شغل EdgeWorkers
cd X:\source\repos\Matryoshka\EdgeWorkers
npm run dev
```

**🚀 تشغيل تلقائي:**
```powershell
cd X:\source\repos\Matryoshka\EdgeWorkers
.\start-all.ps1
```

---

## ❌ مشكلة: `npm run build` failed

### الأعراض
```
[ERROR] Error: Command failed with exit code 1: npm run build
npm error Missing script: "build"
```

### الحل
✅ **تم الإصلاح!** أضفنا script فارغ في `package.json`:

```json
{
  "scripts": {
    "build": "echo 'TypeScript compilation not needed - Wrangler handles it'"
  }
}
```

**لماذا يعمل؟**
- Wrangler يبحث عن build script تلقائياً
- لكن TypeScript compilation يحدث تلقائياً داخل Wrangler
- نحتاج script فارغ فقط لتجنب الخطأ

---

## ❌ مشكلة: Wrangler version warning

### الأعراض
```
▲ [WARNING] The version of Wrangler you are using is now out-of-date.
  Please update to the latest version
```

### الحل (اختياري)
```bash
npm install --save-dev wrangler@latest
```

**ملاحظة:** النسخة الحالية (3.114.16) تعمل بشكل جيد - التحديث اختياري.

---

## ❌ مشكلة: Port 8787 مستخدم بالفعل

### الأعراض
```
Error: listen EADDRINUSE: address already in use :::8787
```

### الحل
**Option 1: إيقاف العملية الأخرى**
```powershell
# إيقاف جميع عمليات wrangler
Get-Process -Name node | Where-Object {$_.CommandLine -like "*wrangler*"} | Stop-Process -Force
```

**Option 2: استخدام port مختلف**
```bash
wrangler dev --port 8788
```

---

## ❌ مشكلة: Cannot connect to Gateway API

### الأعراض
```
Error: connect ECONNREFUSED localhost:5001
```

### الحل
✅ **تأكد من تشغيل Gateway.API أولاً:**

```bash
# Terminal 1: Gateway API
cd WasmMvcRuntime.Data\Gateway.API
dotnet run

# انتظر حتى تظهر:
# Now listening on: https://localhost:5001

# Terminal 2: Edge Worker
cd EdgeWorkers
npm run dev
```

---

## ❌ مشكلة: SSL Certificate Error

### الأعراض
```
Error: unable to verify the first certificate
```

### الحل
✅ **للتطوير المحلي فقط:**

في `wrangler.toml`:
```toml
[vars]
GATEWAY_API_URL = "http://localhost:5001"  # استخدم HTTP بدلاً من HTTPS
```

**أو** في PowerShell:
```powershell
$env:NODE_TLS_REJECT_UNAUTHORIZED = "0"
npm run dev
```

---

## ❌ مشكلة: KV Namespace errors

### الأعراض
```
Error: KV namespace CACHE not found
```

### الحل
✅ **في التطوير المحلي:** هذا طبيعي - Wrangler يستخدم in-memory KV

**في Production:** أنشئ KV namespaces:
```bash
# Create CACHE namespace
wrangler kv namespace create CACHE

# Create RATE_LIMIT namespace
wrangler kv namespace create RATE_LIMIT

# Update wrangler.toml with real IDs
```

---

## ❌ مشكلة: Durable Objects errors

### الأعراض
```
Error: Durable Object class SseConnectionManager not found
```

### الحل
✅ **تحقق من أن `SseConnectionManager` موجود في `src/index.ts`:**

```typescript
export class SseConnectionManager {
  // ...implementation...
}
```

---

## ❌ مشكلة: CORS errors في Browser

### الأعراض
```
Access to fetch at 'http://localhost:8787' from origin 'https://localhost:7158'
has been blocked by CORS policy
```

### الحل
✅ **تحقق من CORS headers في `src/index.ts`:**

```typescript
const corsHeaders = {
  'Access-Control-Allow-Origin': '*',
  'Access-Control-Allow-Methods': 'GET, POST, PUT, DELETE, OPTIONS',
  'Access-Control-Allow-Headers': 'Content-Type, Authorization',
};
```

---

## ✅ اختبار سريع

بعد إصلاح أي مشكلة، جرب:

```bash
# 1. تشغيل Edge Worker
npm run dev

# 2. في terminal آخر: اختبار Health
curl http://localhost:8787/api/edge/health

# يجب أن يرجع:
# {
#   "status": "healthy",
#   "timestamp": "...",
#   "environment": "development"
# }
```

---

## 📋 Checklist التشغيل الناجح

```
✅ Node.js 18+ installed
✅ .NET 10 SDK installed
✅ npm install completed
✅ Gateway.API running FIRST (port 5001)
✅ Then EdgeWorkers (port 8787)
✅ wrangler.toml configured
✅ src/index.ts exists
✅ package.json has "build" script
✅ No port conflicts
✅ CORS headers configured
```

---

## 🚀 التشغيل الصحيح (الترتيب مهم!)

### الطريقة 1: يدوياً

```powershell
# Terminal 1: Gateway API (يبدأ أولاً!)
cd WasmMvcRuntime.Data\Gateway.API
dotnet run

# Terminal 2: EdgeWorkers (بعد Gateway)
cd EdgeWorkers
npm run dev

# Terminal 3: الاختبارات
cd EdgeWorkers
.\test-integration.ps1
```

### الطريقة 2: تلقائياً

```powershell
cd EdgeWorkers
.\start-all.ps1
```

---

## 🆘 الحصول على المساعدة

إذا استمرت المشكلة:

1. **تحقق من Logs:**
   ```bash
   # في EdgeWorkers directory
   cat "C:\Users\<USERNAME>\AppData\Roaming\xdg.config\.wrangler\logs\wrangler-*.log"
   ```

2. **تشغيل في Verbose Mode:**
   ```bash
   wrangler dev --verbose
   ```

3. **إعادة تثبيت Dependencies:**
   ```bash
   rm -rf node_modules package-lock.json
   npm install
   ```

4. **التحقق من Wrangler Version:**
   ```bash
   wrangler --version
   # يجب أن يكون >= 3.0
   ```

5. **راجع دليل التشغيل:**
   ```bash
   cat STARTUP_GUIDE.md
   ```

---

**🎯 تذكر: Gateway.API يجب أن يبدأ قبل EdgeWorkers!**
