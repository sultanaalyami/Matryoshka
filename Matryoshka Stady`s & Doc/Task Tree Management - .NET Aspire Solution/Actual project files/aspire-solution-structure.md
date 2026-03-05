# Task Tree Management - .NET Aspire Solution

## 📁 هيكل الحل الكامل

```
TaskTreeManagement.sln
│
├── src/
│   ├── TaskTreeManagement.AppHost/                    # Aspire AppHost - نقطة البداية
│   │   ├── Program.cs                                 # تكوين وتشغيل جميع المشاريع
│   │   ├── appsettings.json
│   │   └── TaskTreeManagement.AppHost.csproj
│   │
│   ├── TaskTreeManagement.ServiceDefaults/            # إعدادات مشتركة
│   │   ├── Extensions.cs                              # امتدادات مشتركة
│   │   └── TaskTreeManagement.ServiceDefaults.csproj
│   │
│   ├── TaskTreeManagement.Web/                        # React + Vite Frontend
│   │   ├── src/
│   │   │   ├── components/
│   │   │   │   ├── TaskInputArea.tsx
│   │   │   │   ├── TaskTreeTextView.tsx
│   │   │   │   ├── TaskTreeVisualizer.tsx
│   │   │   │   └── EncryptionSimulationDemo.tsx
│   │   │   ├── services/
│   │   │   │   ├── HierarchicalEncryptionManager.ts
│   │   │   │   ├── EncryptedDatabaseManager.ts
│   │   │   │   └── ApiClient.ts
│   │   │   ├── App.tsx
│   │   │   └── main.tsx
│   │   ├── package.json
│   │   ├── vite.config.ts
│   │   └── tsconfig.json
│   │
│   ├── TaskTreeManagement.BlazorWasm/                 # Blazor WebAssembly
│   │   ├── Pages/
│   │   │   ├── Index.razor
│   │   │   ├── TaskManager.razor
│   │   │   └── EncryptionDemo.razor
│   │   ├── Services/
│   │   │   ├── HierarchicalEncryptionManager.cs
│   │   │   ├── EncryptedDatabaseManager.cs
│   │   │   └── SqliteManager.cs
│   │   ├── Program.cs
│   │   └── TaskTreeManagement.BlazorWasm.csproj
│   │
│   ├── TaskTreeManagement.Api/                        # ASP.NET Core Web API
│   │   ├── Controllers/
│   │   │   ├── TasksController.cs
│   │   │   ├── SyncController.cs
│   │   │   └── EncryptionController.cs
│   │   ├── Services/
│   │   │   ├── ITaskService.cs
│   │   │   ├── TaskService.cs
│   │   │   ├── ISyncService.cs
│   │   │   └── SyncService.cs
│   │   ├── Program.cs
│   │   └── TaskTreeManagement.Api.csproj
│   │
│   ├── TaskTreeManagement.Core/                       # مكتبة مشتركة
│   │   ├── Models/
│   │   │   ├── IMainTask.cs
│   │   │   ├── IParentTask.cs
│   │   │   ├── ISubTask.cs
│   │   │   ├── EncryptionLayer.cs
│   │   │   └── DatabaseSchema.cs
│   │   ├── Encryption/
│   │   │   ├── IEncryptionService.cs
│   │   │   ├── HierarchicalEncryptionManager.cs
│   │   │   ├── EncryptedDatabaseManager.cs
│   │   │   └── SqliteManager.cs
│   │   ├── Interfaces/
│   │   │   ├── IKeyManagement.cs
│   │   │   └── ILayerCreation.cs
│   │   └── TaskTreeManagement.Core.csproj
│   │
│   └── TaskTreeManagement.Node/                       # Node.js Service (Optional)
│       ├── src/
│       │   ├── server.ts
│       │   ├── routes/
│       │   │   ├── tasks.ts
│       │   │   └── sync.ts
│       │   └── services/
│       │       └── encryptionService.ts
│       ├── package.json
│       └── tsconfig.json
│
├── tests/
│   ├── TaskTreeManagement.Core.Tests/
│   │   ├── EncryptionTests.cs
│   │   ├── LayerCreationTests.cs
│   │   └── DatabaseTests.cs
│   └── TaskTreeManagement.Api.Tests/
│       ├── TasksControllerTests.cs
│       └── SyncControllerTests.cs
│
├── docs/
│   ├── architecture.md
│   ├── encryption-flow.md
│   └── api-documentation.md
│
├── .gitignore
├── global.json
├── Directory.Build.props
└── README.md
```

## 🎯 التكوينات الرئيسية

### Directory.Build.props
```xml
<Project>
  <PropertyGroup>
    <TargetFramework>net8.0</TargetFramework>
    <Nullable>enable</Nullable>
    <ImplicitUsings>enable</ImplicitUsings>
    <LangVersion>latest</LangVersion>
  </PropertyGroup>
</Project>
```

### global.json
```json
{
  "sdk": {
    "version": "8.0.100",
    "rollForward": "latestMinor"
  }
}
```
