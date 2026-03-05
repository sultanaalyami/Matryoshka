# ⚡ البدء السريع - Quick Start

## 🎯 ما تحتاجه

```
✅ .NET 10 SDK
✅ Node.js 18+
✅ PowerShell أو Git Bash
```

---

## 🚀 التشغيل السريع (3 خطوات)

### الطريقة 1: تلقائي (موصى به)

```powershell
cd X:\source\repos\Matryoshka\EdgeWorkers
.\start-all.ps1
```

**هذا سيفتح:**
- Terminal 1: Gateway.API (Backend)
- Terminal 2: EdgeWorkers (Edge Layer)
- ثم يسألك إذا تريد تشغيل الاختبارات

---

### الطريقة 2: يدوي

**Terminal 1: Gateway.API**
```powershell
cd X:\source\repos\Matryoshka\WasmMvcRuntime.Data\Gateway.API
dotnet run
# انتظر: Now listening on: https://localhost:5001
```

**Terminal 2: EdgeWorkers**
```powershell
cd X:\source\repos\Matryoshka\EdgeWorkers
npm run dev
# انتظر: Listening on http://localhost:8787
```

**Terminal 3: الاختبارات**
```powershell
cd X:\source\repos\Matryoshka\EdgeWorkers
.\test-integration.ps1
```

---

## ✅ التحقق من التشغيل

```powershell
# Test Gateway
curl https://localhost:5001/api/gateway/health -k

# Test Edge
curl http://localhost:8787/api/edge/health

# Test Edge → Gateway
curl http://localhost:8787/api/gateway/health
```

**كل الطلبات يجب أن تعطي HTTP 200** ✅

---

## 🧪 الاختبارات

```powershell
cd EdgeWorkers
.\test-integration.ps1
```

**النتيجة المتوقعة:**
```
Tests Passed:  15
Tests Failed:  0
Total Tests:   15

✅ ALL TESTS PASSED!
```

---

## ❌ مشاكل؟

```powershell
# اقرأ دليل حل المشاكل
cat TROUBLESHOOTING.md

# أو دليل التشغيل الكامل
cat STARTUP_GUIDE.md
```

**أشهر مشكلة:** Gateway API غير مشغل ← شغله أولاً!

---

## 📚 الوثائق

```
✅ QUICK_START.md (هذا الملف)
✅ STARTUP_GUIDE.md (دليل تفصيلي)
✅ TROUBLESHOOTING.md (حل المشاكل)
✅ TESTING_GUIDE.md (دليل الاختبار)
✅ README.md (المعلومات العامة)
```

---

**🎉 هذا كل شيء - استمتع!**
