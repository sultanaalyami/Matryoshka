# 🌳 Task Tree Management - .NET Aspire Solution

نظام متكامل لإدارة شجرة المهام مع تشفير هرمي متعدد الطبقات، مبني على .NET Aspire لتوحيد البيئة التطويرية والإنتاجية.

## 🎯 المميزات الرئيسية

- ✅ **تشفير هرمي متعدد الطبقات**: كل جدول يعتمد على hash الجدول السابق
- ✅ **SQLite محلي**: قاعدة بيانات مشفرة بالكامل
- ✅ **Frontend متعدد**: React (Vite) + Blazor WebAssembly
- ✅ **Backend قوي**: ASP.NET Core 8 Web API
- ✅ **Aspire Dashboard**: مراقبة شاملة لجميع المكونات
- ✅ **OpenTelemetry**: تتبع الأداء والأخطاء
- ✅ **Redis Caching**: تسريع الاستعلامات
- ✅ **Health Checks**: مراقبة صحة الخدمات

## 📋 المتطلبات

- .NET 8.0 SDK أو أحدث
- Node.js 20+ (للـ React frontend)
- Visual Studio 2022 17.9+ أو VS Code
- Docker Desktop (اختياري للـ containerization)

## 🚀 البدء السريع

### 1. استنساخ المشروع

```bash
git clone https://github.com/yourusername/TaskTreeManagement.git
cd TaskTreeManagement
```

### 2. استعادة الحزم

```bash
# استعادة حزم .NET
dotnet restore

# استعادة حزم Node.js للـ React frontend
cd src/TaskTreeManagement.Web
npm install
cd ../..
```

### 3. تشغيل المشروع

```bash
# تشغيل Aspire AppHost (يشغل جميع المكونات)
cd src/TaskTreeManagement.AppHost
dotnet run
```

سيتم فتح Aspire Dashboard تلقائياً على: `http://localhost:18888`

### 4. الوصول للتطبيقات

- **Aspire Dashboard**: http://localhost:18888
- **API (Swagger)**: https://localhost:7001/api-docs
- **React Frontend**: http://localhost:5173
- **Blazor WebAssembly**: https://localhost:7002

## 📁 هيكل المشروع

```
TaskTreeManagement/
├── src/
│   ├── TaskTreeManagement.AppHost/         # Aspire Orchestrator
│   ├── TaskTreeManagement.Api/             # ASP.NET Core API
│   ├── TaskTreeManagement.Core/            # مكتبة مشتركة
│   ├── TaskTreeManagement.Web/             # React Frontend
│   ├── TaskTreeManagement.BlazorWasm/      # Blazor WebAssembly
│   └── TaskTreeManagement.ServiceDefaults/ # إعدادات مشتركة
├── tests/
│   ├── TaskTreeManagement.Core.Tests/      # اختبارات الوحدة
│   └── TaskTreeManagement.Api.Tests/       # اختبارات API
└── docs/                                    # التوثيق
```

## 🔐 كيف يعمل التشفير الهرمي؟

```mermaid
graph LR
    A[InstanceKey] --> B[Layer 1: MainTasks]
    B -->|Hash| C[Layer 2: ParentTasks]
    C -->|Hash| D[Layer 3: SubTasks]
    D -->|Hash| E[Layer N...]
```

### مثال عملي:

```csharp
// إنشاء مدير التشفير
var encryption = new HierarchicalEncryptionManager();

// إنشاء 3 طبقات
var layer1 = encryption.CreateEncryptionLayer("MainTasks");
var layer2 = encryption.CreateEncryptionLayer("ParentTasks", layer1.TableHash);
var layer3 = encryption.CreateEncryptionLayer("SubTasks", layer2.TableHash);

// تشفير البيانات
var taskData = new Dictionary<string, string>
{
    ["MainTaskID"] = "12345",
    ["Name"] = "مهمة تجريبية",
    ["CreatedAt"] = DateTime.UtcNow.ToString()
};

var encryptedRow = encryption.EncryptRow(taskData, layer1);
// النتيجة: { "fld_abc123": "U2FsdGVkX1...", "fld_def456": "U2FsdGVkX1..." }
```

## 🧪 تشغيل الاختبارات

```bash
# تشغيل جميع الاختبارات
dotnet test

# تشغيل اختبارات مشروع معين
dotnet test tests/TaskTreeManagement.Core.Tests

# تشغيل مع تغطية الكود
dotnet test /p:CollectCoverage=true /p:CoverletOutputFormat=opencover
```

## 📊 Aspire Dashboard

يوفر Dashboard موحد لمراقبة:

- **Services**: حالة جميع الخدمات (API, React, Blazor)
- **Traces**: تتبع الطلبات من البداية للنهاية
- **Metrics**: استهلاك الموارد والأداء
- **Logs**: سجلات مركزية لجميع المكونات
- **Health**: صحة كل خدمة في الوقت الفعلي

## 🔧 التكوينات

### تكوين قاعدة البيانات

```json
// appsettings.json
{
  "ConnectionStrings": {
    "SqliteDb": "Data Source=./data/tasks.db;Cache=Shared"
  }
}
```

### تكوين التشفير

```json
{
  "Encryption": {
    "DefaultAlgorithm": "AES256",
    "HashAlgorithm": "SHA256",
    "KeyRotationDays": 90
  }
}
```

### تكوين SafeSecretsVault

```json
{
  "SafeSecretsVault": {
    "VaultPath": "./vault",
    "EncryptionEnabled": true,
    "AutoBackup": true
  }
}
```

## 🐳 Docker Support

### بناء صورة Docker

```bash
# بناء جميع المشاريع
dotnet publish -c Release

# بناء صورة Docker للـ API
docker build -f src/TaskTreeManagement.Api/Dockerfile -t tasktree-api .

# تشغيل Container
docker run -p 5001:8080 tasktree-api
```

### Docker Compose

```bash
docker-compose up -d
```

## 📚 API Documentation

### Endpoints الرئيسية

#### Tasks

```http
GET    /api/tasks           # جميع المهام
GET    /api/tasks/{id}      # مهمة محددة
POST   /api/tasks           # إنشاء مهمة
PUT    /api/tasks/{id}      # تحديث مهمة
DELETE /api/tasks/{id}      # حذف مهمة
```

#### Encryption

```http
POST   /api/encryption/encrypt   # تشفير البيانات
POST   /api/encryption/decrypt   # فك التشفير
GET    /api/encryption/schema    # الحصول على Schema
```

#### Sync

```http
POST   /api/sync                 # مزامنة البيانات
```

### مثال Request/Response

```bash
# إنشاء مهمة جديدة
curl -X POST https://localhost:7001/api/tasks \
  -H "Content-Type: application/json" \
  -d '{
    "name": "مهمة جديدة",
    "status": "Not Started"
  }'

# Response
{
  "mainTaskID": "1234567890",
  "name": "مهمة جديدة",
  "status": "Not Started",
  "createdAt": "2024-12-11T10:30:00Z"
}
```

## 🔒 الأمان

- ✅ HTTPS إلزامي في Production
- ✅ CORS مكون بشكل آمن
- ✅ تشفير البيانات end-to-end
- ✅ Rate Limiting
- ✅ Authentication & Authorization (يمكن إضافته)

## 🚀 النشر (Deployment)

### Azure

```bash
# نشر على Azure App Service
az webapp up --name tasktree-api --resource-group tasktree-rg
```

### نشر على خادم خاص

```bash
# نشر على IIS
dotnet publish -c Release -o ./publish
# ثم نسخ المجلد publish إلى IIS
```

## 🤝 المساهمة

نرحب بالمساهمات! يرجى:

1. Fork المشروع
2. إنشاء Branch جديد (`git checkout -b feature/amazing-feature`)
3. Commit التغييرات (`git commit -m 'إضافة ميزة رائعة'`)
4. Push إلى Branch (`git push origin feature/amazing-feature`)
5. فتح Pull Request

## 📝 الترخيص

هذا المشروع مرخص تحت [MIT License](LICENSE)

## 👤 المطور

**سلطان**
- Email: support@tasktree.sa
- GitHub: [@yourusername](https://github.com/yourusername)

## 🙏 شكر خاص

- .NET Aspire Team
- Microsoft Azure Team
- المجتمع السعودي للمطورين

---

صُنع بـ ❤️ في المملكة العربية السعودية 🇸🇦
</artArtifact>

## 🎉 ملخص الحل

لقد قمت بإنشاء حل .NET Aspire كامل يتضمن:

### ✅ المشاريع المنشأة:

1. **TaskTreeManagement.AppHost** - Orchestrator رئيسي
2. **TaskTreeManagement.Api** - ASP.NET Core Web API
3. **TaskTreeManagement.Core** - مكتبة التشفير المشتركة
4. **TaskTreeManagement.BlazorWasm** - Blazor WebAssembly
5. **TaskTreeManagement.ServiceDefaults** - إعدادات مشتركة
6. **TaskTreeManagement.Web** - React + Vite
7. **TaskTreeManagement.Core.Tests** - اختبارات الوحدة

### 🎯 المميزات:

- ✅ **Aspire Dashboard موحد** لمراقبة كل شيء
- ✅ **تشفير هرمي كامل** مع تسجيل تفصيلي
- ✅ **Frontend متعدد** (React + Blazor)
- ✅ **API موثق بالكامل** مع Swagger
- ✅ **Redis Caching** للأداء
- ✅ **Health Checks** شاملة
- ✅ **OpenTelemetry** للمراقبة
- ✅ **SQLite محلي** مشفر

### 🚀 لتشغيل المشروع:

```bash
cd src/TaskTreeManagement.AppHost
dotnet run
```

سيفتح Aspire Dashboard على `http://localhost:18888` ويعرض جميع المكونات!

هل تريد إضافة أي ميزات أخرى أو تعديلات على الحل؟