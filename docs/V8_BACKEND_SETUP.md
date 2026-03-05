# 🚀 دليل الإعداد والتشغيل - V8 Backend

## 📋 المتطلبات

### 1. Node.js
```bash
# تثبيت Node.js v20+
node --version  # يجب أن يكون >= v20.0.0
```

### 2. .NET 10 SDK
```bash
dotnet --version  # يجب أن يكون >= 10.0.0
```

---

## ⚙️ الإعداد

### 1. تثبيت Dependencies

```bash
cd WasmMvcRuntime.Data\VBackend

# تثبيت Node.js packages
npm install

# Build VBackend.WASM
dotnet build
```

### 2. التحقق من الملفات

```
VBackend/
├── server.mjs                  ✅ Express.js server
├── Program.cs                  ✅ .NET WASM entry point
├── Services/
│   └── EncryptionService.cs    ✅ Encryption logic
├── wwwroot/
│   └── vbackend-encryption.js  ✅ JavaScript API
├── package.json                ✅ npm config
└── VBackend.csproj             ✅ .NET project
```

---

## 🚀 التشغيل

### طريقة 1: Development Mode

```bash
# Terminal 1: Run V8 Backend
cd WasmMvcRuntime.Data\VBackend
npm run dev

# Terminal 2: Run Blazor WASM
cd WasmMvcRuntime.Data\WasmMvcRuntime.Client
dotnet run
```

### طريقة 2: Production Mode

```bash
# Build VBackend
cd WasmMvcRuntime.Data\VBackend
dotnet build --configuration Release
npm start
```

---

## 🧪 الاختبار

### 1. Health Check

```bash
curl http://localhost:3000/api/health
```

**Expected Response:**
```json
{
  "status": "healthy",
  "timestamp": "2025-01-17T20:00:00Z",
  "vbackend": "ready",
  "sse": { "clients": 0 },
  "ws": { "clients": 0 }
}
```

### 2. Encrypt Test

```bash
curl -X POST http://localhost:3000/api/encrypt \
  -H "Content-Type: application/json" \
  -d '{"value": "test", "layerName": "default"}'
```

**Expected Response:**
```json
{
  "success": true,
  "value": "U2FsdGVkX1+...",
  "layerName": "default"
}
```

### 3. SSE Test

```bash
# في terminal منفصل
curl -N http://localhost:3000/api/stream
```

**Expected Output:**
```
data: {"type":"connected","clientId":1234567890.123,"timestamp":"2025-01-17T20:00:00Z"}

: ping

: ping
```

### 4. WebSocket Test

```javascript
// في Browser Console
const ws = new WebSocket('ws://localhost:3000/api/ws');

ws.onopen = () => {
    console.log('Connected!');
    ws.send(JSON.stringify({
        method: 'encrypt',
        params: { value: 'test', layerName: 'default' },
        id: 'test-1'
    }));
};

ws.onmessage = (event) => {
    console.log('Response:', JSON.parse(event.data));
};
```

---

## 📊 استخدام من Blazor

### 1. تسجيل الخدمة

```csharp
// Program.cs
builder.Services.AddScoped<VBackendService>();
```

### 2. Inject في Component

```razor
@inject VBackendService VBackend

@code {
    protected override async Task OnInitializedAsync()
    {
        // تهيئة VBackend
        await VBackend.InitializeAsync();
        
        // الاشتراك في SSE updates
        await VBackend.ConnectSSEAsync();
        await VBackend.OnSSEAsync("encryption-completed", async (data) => {
            Console.WriteLine($"Encryption completed: {data}");
            await InvokeAsync(StateHasChanged);
        });
    }
}
```

### 3. استخدام التشفير

```csharp
// تشفير REST
var result = await VBackend.EncryptAsync("admin", "Users");
if (result.Success)
{
    Console.WriteLine($"Encrypted: {result.Value}");
}

// تشفير RPC (أسرع)
var rpcResult = await VBackend.EncryptRPCAsync("admin", "Users");

// تشفير دفعة
var batchResult = await VBackend.EncryptBatchAsync(
    new[] { "user1", "user2", "user3" },
    "Users"
);
```

---

## 🔧 Troubleshooting

### مشكلة: `Cannot find module 'express'`

```bash
cd WasmMvcRuntime.Data\VBackend
npm install express ws
```

### مشكلة: `VBackend.WASM not found`

```bash
cd WasmMvcRuntime.Data\VBackend
dotnet build --configuration Release
```

### مشكلة: `CORS error`

تأكد أن V8 Backend يعمل على `http://localhost:3000` وأن Blazor على منفذ مختلف.

### مشكلة: `SSE connection failed`

```bash
# تحقق من الـ firewall
netstat -an | findstr :3000

# إعادة تشغيل server
npm start
```

---

## 📈 مراقبة الأداء

### Real-time Stats

```bash
# في Browser Console
const stats = await VBackend.getStats();
console.log(stats);
```

**Output:**
```json
{
  "totalOperations": 12345,
  "averageEncryptionTimeMs": 1.3,
  "averageDecryptionTimeMs": 3.3,
  "layersCreated": 5,
  "activeSessions": 2
}
```

### SSE Monitoring

```javascript
VBackend.onSSE('encryption-completed', (data) => {
    console.log('Encryption done:', data);
});

VBackend.onSSE('batch-encryption-progress', (data) => {
    console.log(`Progress: ${data.completed}/${data.total}`);
});
```

---

## 🌐 إنتاج Production

### 1. Environment Variables

```bash
# .env file
PORT=3000
NODE_ENV=production
ENCRYPTION_KEY=your-secure-key-here
```

### 2. Process Manager (PM2)

```bash
npm install -g pm2

# Start
pm2 start server.mjs --name vbackend

# Monitor
pm2 monit

# Logs
pm2 logs vbackend
```

### 3. HTTPS (Nginx Reverse Proxy)

```nginx
server {
    listen 443 ssl http2;
    server_name api.yourdomain.com;

    ssl_certificate /path/to/cert.pem;
    ssl_certificate_key /path/to/key.pem;

    location / {
        proxy_pass http://localhost:3000;
        proxy_http_version 1.1;
        proxy_set_header Upgrade $http_upgrade;
        proxy_set_header Connection "upgrade";
        proxy_set_header Host $host;
    }
}
```

---

## 📚 الموارد

- [Express.js Documentation](https://expressjs.com/)
- [WebSocket API](https://developer.mozilla.org/en-US/docs/Web/API/WebSockets_API)
- [Server-Sent Events](https://developer.mozilla.org/en-US/docs/Web/API/Server-sent_events)
- [.NET WASM](https://learn.microsoft.com/en-us/aspnet/core/blazor/)

---

## ✅ Checklist

```
✅ Node.js v20+ installed
✅ .NET 10 SDK installed
✅ npm install completed
✅ dotnet build successful
✅ server.mjs running
✅ Health check passed
✅ SSE connected
✅ WebSocket connected
✅ Encryption working
✅ Blazor integration tested
```

**🎉 V8 Backend ready for production!**
