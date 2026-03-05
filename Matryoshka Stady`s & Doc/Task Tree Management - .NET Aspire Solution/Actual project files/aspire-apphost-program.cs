using Microsoft.Extensions.Hosting;

var builder = DistributedApplication.CreateBuilder(args);

// ==================== قاعدة البيانات ====================

// SQLite للبيانات المحلية
var sqliteDb = builder.AddContainer("sqlite-db", "keinos/sqlite3", "latest")
    .WithBindMount("./data", "/data")
    .WithEntrypoint("/bin/sh")
    .WithArgs("-c", "sqlite3 /data/tasks.db");

// Redis للـ Caching (اختياري)
var redis = builder.AddRedis("cache")
    .WithRedisCommander();

// ==================== Backend Services ====================

// ASP.NET Core Web API
var apiService = builder.AddProject<Projects.TaskTreeManagement_Api>("api")
    .WithReference(sqliteDb)
    .WithReference(redis)
    .WithEnvironment("ASPNETCORE_ENVIRONMENT", builder.Environment.EnvironmentName);

// Node.js Service (اختياري للمقارنة)
var nodeService = builder.AddNpmApp("node-service", "../TaskTreeManagement.Node")
    .WithHttpEndpoint(port: 3001, env: "PORT")
    .WithExternalHttpEndpoints()
    .PublishAsDockerFile();

// ==================== Frontend Applications ====================

// React + Vite Frontend
var reactApp = builder.AddNpmApp("react-web", "../TaskTreeManagement.Web")
    .WithReference(apiService)
    .WithEnvironment("VITE_API_URL", apiService.GetEndpoint("http"))
    .WithHttpEndpoint(port: 5173, env: "PORT")
    .WithExternalHttpEndpoints()
    .PublishAsDockerFile();

// Blazor WebAssembly
var blazorApp = builder.AddProject<Projects.TaskTreeManagement_BlazorWasm>("blazor-wasm")
    .WithReference(apiService)
    .WithEnvironment("ApiBaseUrl", apiService.GetEndpoint("http"));

// ==================== تكوين HTTPS ====================

// تفعيل HTTPS Development Certificate
if (builder.Environment.IsDevelopment())
{
    apiService.WithEnvironment("ASPNETCORE_URLS", "https://+:7001;http://+:5001");
    blazorApp.WithEnvironment("ASPNETCORE_URLS", "https://+:7002;http://+:5002");
}

// ==================== Monitoring & Observability ====================

// OpenTelemetry للمراقبة
builder.AddProject<Projects.TaskTreeManagement_ServiceDefaults>("service-defaults");

// Dashboard موحد
builder.AddProject<Projects.Aspire_Dashboard>("aspire-dashboard")
    .ExcludeFromManifest();

// ==================== بناء وتشغيل التطبيق ====================

var app = builder.Build();

await app.RunAsync();
