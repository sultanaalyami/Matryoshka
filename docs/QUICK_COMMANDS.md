# ⚡ Quick Command Reference

## 🚀 التشغيل السريع

### Blazor WASM فقط
```bash
cd X:\source\repos\Matryoshka
dotnet run --project WasmMvcRuntime.Data\WasmMvcRuntime.Client\WasmMvcRuntime.Client.csproj
```

### VBackend + Blazor WASM
```bash
# Terminal 1
cd X:\source\repos\Matryoshka\WasmMvcRuntime.Data\VBackend
npm start

# Terminal 2
cd X:\source\repos\Matryoshka
dotnet run --project WasmMvcRuntime.Data\WasmMvcRuntime.Client\WasmMvcRuntime.Client.csproj
```

### الأمثلة
```bash
cd X:\source\repos\Matryoshka

# Complete Example
dotnet run --project Matryoshka.csproj -- complete

# Tamper Detection
dotnet run --project Matryoshka.csproj -- tamper

# Performance Benchmark
dotnet run --project Matryoshka.csproj -- perf

# All Examples
dotnet run --project Matryoshka.csproj -- all
```

---

## 🔧 البناء

```bash
# Build all
dotnet build

# Clean + Build
dotnet clean
dotnet build

# Release build
dotnet build -c Release

# Restore packages
dotnet restore
```

---

## 🧪 الاختبار

```bash
# Run all tests
dotnet test

# Run specific test
dotnet test --filter MerkleKeyTreeTests

# Verbose output
dotnet test --logger "console;verbosity=detailed"
```

---

## 🌐 VBackend

```bash
cd WasmMvcRuntime.Data\VBackend

# Install dependencies
npm install

# Start server
npm start

# Start with watch mode
npm run dev

# Test health
curl http://localhost:5000/api/health

# Test encrypt
curl -X POST http://localhost:5000/api/encrypt \
  -H "Content-Type: application/json" \
  -d '{"value":"test","layerName":"default"}'
```

---

## 🔍 التحقق

```bash
# Check .NET version
dotnet --version

# Check Node.js
node --version

# Check npm
npm --version

# List projects
dotnet sln list

# Find process on port
netstat -ano | findstr :7158
netstat -ano | findstr :5000
```

---

## 🧹 التنظيف

```bash
# Clean .NET
dotnet clean
rm -rf bin obj

# Clean VBackend
cd WasmMvcRuntime.Data\VBackend
rm -rf node_modules package-lock.json
npm install

# Clean all temp files
git clean -fdx
```

---

## 🐛 Troubleshooting

```bash
# Port already in use (Windows)
netstat -ano | findstr :7158
taskkill /PID <PID> /F

# Port already in use (Linux/Mac)
lsof -i :7158
kill -9 <PID>

# Reset everything
dotnet clean
rm -rf bin obj
dotnet restore
dotnet build
```

---

## 📊 الإحصائيات

```bash
# Count lines of code
cloc src/ --exclude-dir=bin,obj

# Project size
du -sh .

# List all files
find . -name "*.cs" | wc -l
```

---

## 🔐 Merkle Tree Examples

```bash
# Complete workflow
dotnet run --project Matryoshka.csproj -- 1

# Security demo
dotnet run --project Matryoshka.csproj -- 2

# Performance test
dotnet run --project Matryoshka.csproj -- 3

# Run everything
dotnet run --project Matryoshka.csproj -- 4
```

---

## 🌐 URLs

```bash
# Blazor WASM
https://localhost:7158

# VBackend API
http://localhost:5000

# VBackend Health
http://localhost:5000/api/health

# VBackend SSE
http://localhost:5000/api/stream

# VBackend WebSocket
ws://localhost:5000/api/ws
```

---

## 📚 Documentation

```bash
# Open in browser
start docs\RUNNING_GUIDE.md
start docs\QUICK_START_RUNNING.md
start docs\TROUBLESHOOTING_GUIDE.md
start docs\VBACKEND_FIX.md
start README_MERKLE.md
```

---

## 🎯 Common Workflows

### First Time Setup
```bash
# 1. Clone
git clone <repo> Matryoshka
cd Matryoshka

# 2. Restore
dotnet restore
cd WasmMvcRuntime.Data\VBackend
npm install
cd ..\..

# 3. Build
dotnet build

# 4. Run
dotnet run --project Matryoshka.csproj -- complete
```

### Daily Development
```bash
# 1. Pull latest
git pull origin main

# 2. Restore (if needed)
dotnet restore

# 3. Build
dotnet build

# 4. Run
dotnet run --project WasmMvcRuntime.Data\WasmMvcRuntime.Client\WasmMvcRuntime.Client.csproj
```

### Production Deployment
```bash
# 1. Clean build
dotnet clean
dotnet build -c Release

# 2. Publish
dotnet publish -c Release -o ./publish

# 3. Deploy
# Copy ./publish to server
```

---

**⚡ حفظ هذا الملف للرجوع السريع!**
