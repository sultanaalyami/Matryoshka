# 🧪 دليل الاختبار الكامل - Edge + Gateway + WASM

## 📋 المحتويات

1. [إعداد البيئة](#إعداد-البيئة)
2. [تشغيل Edge Worker](#تشغيل-edge-worker)
3. [تشغيل Gateway API](#تشغيل-gateway-api)
4. [تشغيل WASM Client](#تشغيل-wasm-client)
5. [اختبار التكامل](#اختبار-التكامل)
6. [اختبار الأداء](#اختبار-الأداء)

---

## 1️⃣ إعداد البيئة

### المتطلبات

```
✅ Node.js 18+ (للـ Wrangler)
✅ .NET 10 SDK
✅ Wrangler CLI
```

### التثبيت

```bash
# 1. تثبيت Wrangler globally (اختياري)
npm install -g wrangler

# 2. تثبيت dependencies للـ Edge Worker
cd X:\source\repos\Matryoshka\EdgeWorkers
npm install

# 3. Login to Cloudflare (للنشر فقط - اختياري)
wrangler login
```

---

## 2️⃣ تشغيل Edge Worker (محلياً)

### Terminal 1: Edge Worker

```bash
cd X:\source\repos\Matryoshka\EdgeWorkers
npm run dev
```

**Output المتوقع:**
```
⛅️ wrangler 3.94.0
-------------------
⎔ Starting local server...
╭──────────────────────────────────────────────────────────────╮
│  [b] open a browser, [d] open Devtools, [l] turn off local mode, [c] clear console, [x] to exit │
╰──────────────────────────────────────────────────────────────╯
⎔ Listening on http://localhost:8787
```

**الـ Endpoints المتاحة:**
```
✅ http://localhost:8787/api/edge/health
✅ http://localhost:8787/api/edge/cache
✅ http://localhost:8787/api/edge/sse/connect
✅ http://localhost:8787/api/edge/proxy
```

---

## 3️⃣ تشغيل Gateway API

### Terminal 2: Gateway API

```bash
cd X:\source\repos\Matryoshka\WasmMvcRuntime.Data\Gateway.API
dotnet run
```

**Output المتوقع:**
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

---

## 4️⃣ تشغيل WASM Client

### Terminal 3: Blazor WASM

```bash
cd X:\source\repos\Matryoshka\WasmMvcRuntime.Data\WasmMvcRuntime.Client
dotnet run
```

**Output المتوقع:**
```
Now listening on: https://localhost:7158
```

**افتح في المتصفح:**
```
https://localhost:7158
```

---

## 5️⃣ اختبار التكامل

### Test 1: Health Check (Edge → Gateway)

```bash
# Edge Worker Health
curl http://localhost:8787/api/edge/health

# Gateway Health (عبر Edge)
curl http://localhost:8787/api/gateway/health
```

**Response المتوقع:**
```json
{
  "status": "healthy",
  "timestamp": "2025-01-18T...",
  "environment": "development",
  "version": "1.0.0"
}
```

---

### Test 2: Cache (Edge KV)

```bash
# Set cache
curl -X POST http://localhost:8787/api/edge/cache?key=test1 \
  -H "Content-Type: application/json" \
  -d '{"value":"Hello Edge!","ttl":60}'

# Get cache
curl http://localhost:8787/api/edge/cache?key=test1

# Delete cache
curl -X DELETE http://localhost:8787/api/edge/cache?key=test1
```

**Response مثال:**
```json
{
  "success": true,
  "key": "test1",
  "value": "Hello Edge!",
  "cached": true
}
```

---

### Test 3: SSE (Edge Durable Object)

```bash
# في Terminal جديد
curl http://localhost:8787/api/edge/sse/connect?userId=user123
```

**Output المتوقع (Stream):**
```
event: connected
data: {"connectionId":"...","userId":"user123","timestamp":"..."}

event: heartbeat
data: {"timestamp":"..."}

event: heartbeat
data: {"timestamp":"..."}
```

---

### Test 4: Proxy (Edge → Gateway → Backend)

```bash
# عبر Edge Worker
curl -X POST http://localhost:8787/api/gateway/proxy \
  -H "Content-Type: application/json" \
  -d '{
    "endpoint": "/api/users",
    "method": "GET",
    "userId": "user123",
    "enableCache": true
  }'
```

**Response المتوقع:**
```json
{
  "requestId": "...",
  "success": true,
  "statusCode": 200,
  "data": "...",
  "processingTimeMs": 123,
  "fromCache": false
}
```

**Headers المضافة من Edge:**
```
X-Edge-Worker: matryoshka-edge-gateway
X-Edge-Location: LAX (مثال)
```

---

### Test 5: Rate Limiting (Edge)

```bash
# إرسال 150 request (تجاوز الحد 100)
for i in {1..150}; do
  curl http://localhost:8787/api/gateway/health
done
```

**بعد 100 request:**
```json
{
  "error": "Rate limit exceeded",
  "retryAfter": 60
}
```

**HTTP Status:** `429 Too Many Requests`

---

## 6️⃣ اختبار التكامل الكامل (E2E)

### Scenario 1: WASM → Edge → Gateway → Backend

```javascript
// في Blazor WASM (Browser Console)

// 1. Configure GatewayClient to use Edge
const edgeUrl = "http://localhost:8787";

// 2. Send request
const response = await fetch(`${edgeUrl}/api/gateway/proxy`, {
  method: 'POST',
  headers: { 'Content-Type': 'application/json' },
  body: JSON.stringify({
    endpoint: '/api/users',
    method: 'GET',
    userId: 'user123'
  })
});

const data = await response.json();
console.log('Response:', data);
console.log('Edge Worker:', response.headers.get('X-Edge-Worker'));
console.log('Edge Location:', response.headers.get('X-Edge-Location'));
```

---

### Scenario 2: SSE Real-time (WASM → Edge → Gateway)

```javascript
// في Blazor WASM

// 1. Connect to Edge SSE
const eventSource = new EventSource('http://localhost:8787/api/edge/sse/connect?userId=user123');

eventSource.addEventListener('connected', (e) => {
  console.log('Connected to Edge:', JSON.parse(e.data));
});

eventSource.addEventListener('heartbeat', (e) => {
  console.log('Heartbeat from Edge:', JSON.parse(e.data));
});

// 2. إرسال رسالة عبر Gateway
await fetch('http://localhost:8787/api/gateway/sse/send', {
  method: 'POST',
  headers: { 'Content-Type': 'application/json' },
  body: JSON.stringify({
    type: 1,
    eventType: 'test',
    data: '{"message":"Hello from WASM!"}'
  })
});
```

---

## 7️⃣ اختبار الأداء

### Benchmark 1: Latency (Edge vs Direct Gateway)

```bash
# Direct to Gateway
time curl https://localhost:5001/api/gateway/health

# Via Edge Worker
time curl http://localhost:8787/api/gateway/health
```

**النتائج المتوقعة:**
```
Direct:  ~20ms
Edge:    ~25ms (overhead: ~5ms)
```

---

### Benchmark 2: Cache Performance

```bash
# First request (no cache)
time curl http://localhost:8787/api/gateway/proxy \
  -X POST -H "Content-Type: application/json" \
  -d '{"endpoint":"/api/users","method":"GET"}'

# Second request (from Edge KV cache)
time curl http://localhost:8787/api/gateway/proxy \
  -X POST -H "Content-Type: application/json" \
  -d '{"endpoint":"/api/users","method":"GET"}'
```

**النتائج المتوقعة:**
```
Without Edge Cache:  ~150ms
With Edge Cache:     ~10ms (90%+ faster!)
```

---

## 8️⃣ Architecture Overview

```
┌──────────────────────────────────────────────────────┐
│  Blazor WASM Client (Browser)                       │
│  https://localhost:7158                              │
└────────────────┬─────────────────────────────────────┘
                 │ HTTP/SSE
                 ↓
┌──────────────────────────────────────────────────────┐
│  Cloudflare Edge Worker (Local Dev)                 │
│  http://localhost:8787                               │
│  ├─ KV Cache                                         │
│  ├─ Rate Limiting                                    │
│  ├─ Durable Objects (SSE)                            │
│  └─ Request Routing                                  │
└────────────────┬─────────────────────────────────────┘
                 │ HTTPS
                 ↓
┌──────────────────────────────────────────────────────┐
│  Gateway.API (.NET 10)                               │
│  https://localhost:5001                              │
│  ├─ GatewayController                                │
│  ├─ SseController                                    │
│  └─ BackendProxyService                              │
└────────────────┬─────────────────────────────────────┘
                 │ HTTP
                 ↓
┌──────────────────────────────────────────────────────┐
│  Serverless Backend (Azure Functions/AWS Lambda)    │
│  (سيتم تطويره لاحقاً)                               │
└──────────────────────────────────────────────────────┘
```

---

## 9️⃣ Troubleshooting

### مشكلة: Edge Worker لا يبدأ

```bash
# حل: إعادة تثبيت dependencies
cd EdgeWorkers
rm -rf node_modules package-lock.json
npm install
npm run dev
```

---

### مشكلة: CORS Error

```bash
# حل: تحقق من CORS headers في index.ts
# يجب أن تكون موجودة في جميع الـ responses
```

---

### مشكلة: Gateway API لا يستجيب

```bash
# حل: تحقق من أن Gateway يعمل
curl https://localhost:5001/api/gateway/health

# تأكد من تحديث GATEWAY_API_URL في wrangler.toml
```

---

## 🎯 الخلاصة

```
✅ Edge Worker: يعمل محلياً على port 8787
✅ Gateway API: يعمل على port 5001
✅ WASM Client: يعمل على port 7158
✅ Cache: KV Namespace
✅ SSE: Durable Objects
✅ Rate Limiting: KV Namespace
✅ Proxy: Edge → Gateway → Backend
```

**🚀 النظام الكامل جاهز للاختبار!**
