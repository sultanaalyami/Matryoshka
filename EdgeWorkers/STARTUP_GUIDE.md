# 🚀 دليل التشغيل الكامل - خطوة بخطوة

## ⚠️ الترتيب مهم جداً!

يجب تشغيل المكونات بهذا **الترتيب الدقيق**:

```
1. Gateway.API (Backend) ← يجب أن يبدأ أولاً
2. EdgeWorkers (Edge Layer)
3. WASM Client (Frontend) ← اختياري للاختبار
```

---

## 📋 الخطوات التفصيلية

### الخطوة 1️⃣: تشغيل Gateway.API

**Terminal 1: PowerShell**

```powershell
# 1. انتقل للمجلد
cd X:\source\repos\Matryoshka\WasmMvcRuntime.Data\Gateway.API

# 2. شغل Gateway API
dotnet run
```

**✅ انتظر حتى ترى:**
```
═══════════════════════════════════════════════════════════════
  🚀 Gateway API Started
═══════════════════════════════════════════════════════════════
  📍 Proxy: /api/gateway/proxy
  📡 SSE Connect: /api/gateway/sse/connect
  ❤️  Health: /api/gateway/health
═══════════════════════════════════════════════════════════════
Now listening on: https://localhost:5001
```

**🧪 اختبر أن Gateway يعمل:**
```powershell
# في Terminal جديد
curl https://localhost:5001/api/gateway/health -k

# يجب أن يرجع:
# {
#   "status": "Healthy",
#   "timestamp": "...",
#   "uptime": "..."
# }
```

---

### الخطوة 2️⃣: تشغيل Edge Worker

**Terminal 2: PowerShell أو Git Bash**

```powershell
# 1. انتقل للمجلد
cd X:\source\repos\Matryoshka\EdgeWorkers

# 2. شغل Edge Worker
npm run dev
```

**✅ انتظر حتى ترى:**
```
⛅️ wrangler 3.114.16
-------------------
⎔ Starting local server...
⎔ Listening on http://localhost:8787
```

**🧪 اختبر أن Edge يعمل:**
```bash
# في Terminal جديد
curl http://localhost:8787/api/edge/health

# يجب أن يرجع:
# {
#   "status": "healthy",
#   "timestamp": "...",
#   "environment": "development"
# }
```

---

### الخطوة 3️⃣: اختبار التكامل

**Terminal 3: PowerShell**

```powershell
cd X:\source\repos\Matryoshka\EdgeWorkers
.\test-integration.ps1
```

**✅ النتائج المتوقعة:**
```
═══════════════════════════════════════════════════════════════
  🧪 Matryoshka Integration Test Suite
═══════════════════════════════════════════════════════════════

1️⃣  Health Checks
───────────────────────────────────────────────────────────────
Testing Edge Worker Health... ✅ PASSED (HTTP 200)
Testing Gateway Health (via Edge)... ✅ PASSED (HTTP 200)
Testing Gateway Health (direct)... ✅ PASSED (HTTP 200)

2️⃣  Edge Cache (KV Namespace)
Testing Set Cache... ✅ PASSED (HTTP 200)
Testing Get Cache... ✅ PASSED (HTTP 200)
Testing Delete Cache... ✅ PASSED (HTTP 200)
Verifying cache deletion... ✅ PASSED

3️⃣  Proxy (Edge → Gateway)
Testing Proxy Health Check... ✅ PASSED (HTTP 200)
Testing Proxy Metrics... ✅ PASSED (HTTP 200)

...

═══════════════════════════════════════════════════════════════
  📊 Test Results
═══════════════════════════════════════════════════════════════

  Tests Passed:  15
  Tests Failed:  0
  Total Tests:   15

  ✅ ALL TESTS PASSED!

═══════════════════════════════════════════════════════════════
```

---

## 🐛 استكشاف الأخطاء

### ❌ مشكلة: Gateway API لا يبدأ

**الأعراض:**
```
Unable to configure HTTPS endpoint. No server certificate was specified
```

**الحل:**
```powershell
# توليد شهادة تطوير
dotnet dev-certs https --trust

# ثم أعد تشغيل Gateway
cd X:\source\repos\Matryoshka\WasmMvcRuntime.Data\Gateway.API
dotnet run
```

---

### ❌ مشكلة: Port 5001 مستخدم

**الأعراض:**
```
Failed to bind to address https://localhost:5001: address already in use
```

**الحل:**
```powershell
# إيقاف العملية القديمة
Get-Process -Name dotnet | Where-Object {$_.Path -like "*Gateway.API*"} | Stop-Process -Force

# أو استخدم port مختلف في appsettings.json
```

---

### ❌ مشكلة: Edge Worker يفشل في الاتصال بـ Gateway

**الأعراض:**
```
Error: internal error; reference = 0boq08ini8jhohsnui2n6c8f
```

**الحل:**

1. **تأكد من أن Gateway يعمل أولاً:**
   ```powershell
   curl https://localhost:5001/api/gateway/health -k
   ```

2. **تحقق من URL في `wrangler.toml`:**
   ```toml
   [vars]
   GATEWAY_API_URL = "https://localhost:5001"
   ```

3. **إذا استمرت المشكلة، استخدم HTTP بدلاً من HTTPS:**
   ```toml
   [vars]
   GATEWAY_API_URL = "http://localhost:5001"
   ```
   
   **ثم في Gateway.API/appsettings.json:**
   ```json
   {
     "Kestrel": {
       "Endpoints": {
         "Http": {
           "Url": "http://localhost:5001"
         }
       }
     }
   }
   ```

---

## 📊 Checklist التشغيل الناجح

قبل تشغيل الاختبارات، تأكد من:

```
✅ .NET 10 SDK installed
✅ Node.js 18+ installed
✅ Gateway.API dependencies restored (dotnet restore)
✅ EdgeWorkers dependencies installed (npm install)
✅ Dev certificates trusted (dotnet dev-certs https --trust)
✅ No port conflicts (5001, 8787)
✅ Terminal 1: Gateway.API running
✅ Terminal 2: EdgeWorkers running
✅ Both show "listening" messages
```

---

## 🎯 اختبار سريع (بعد التشغيل)

```powershell
# Test 1: Gateway Direct
curl https://localhost:5001/api/gateway/health -k
# Expected: HTTP 200 + JSON

# Test 2: Edge Worker
curl http://localhost:8787/api/edge/health
# Expected: HTTP 200 + JSON

# Test 3: Edge → Gateway (Proxy)
curl http://localhost:8787/api/gateway/health
# Expected: HTTP 200 + JSON (with X-Edge-Worker header)
```

**إذا نجحت جميع الاختبارات الثلاثة ← شغل test-integration.ps1**

---

## 🚀 تشغيل سريع (One-liner)

**PowerShell:**
```powershell
# Terminal 1
Start-Process powershell -ArgumentList "-NoExit", "-Command", "cd X:\source\repos\Matryoshka\WasmMvcRuntime.Data\Gateway.API; dotnet run"

# انتظر 5 ثوان

# Terminal 2
Start-Process powershell -ArgumentList "-NoExit", "-Command", "cd X:\source\repos\Matryoshka\EdgeWorkers; npm run dev"

# انتظر 3 ثوان

# Terminal 3 (الاختبارات)
cd X:\source\repos\Matryoshka\EdgeWorkers
.\test-integration.ps1
```

---

**🎉 الآن النظام جاهز للاختبار الكامل!**
