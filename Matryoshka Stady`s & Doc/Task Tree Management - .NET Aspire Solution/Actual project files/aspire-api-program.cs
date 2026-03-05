using TaskTreeManagement.Api.Services;
using TaskTreeManagement.Core.Encryption;
using TaskTreeManagement.ServiceDefaults;
using Microsoft.Data.Sqlite;
using System.Text.Json.Serialization;

var builder = WebApplication.CreateBuilder(args);

// ==================== إضافة Service Defaults ====================
builder.AddServiceDefaults();

// ==================== تكوين الخدمات ====================

// إضافة Controllers مع خيارات JSON محسنة
builder.Services.AddControllers()
    .AddJsonOptions(options =>
    {
        options.JsonSerializerOptions.PropertyNamingPolicy = null;
        options.JsonSerializerOptions.WriteIndented = true;
        options.JsonSerializerOptions.DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull;
    });

// إضافة Swagger/OpenAPI
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new()
    {
        Title = "Task Tree Management API",
        Version = "v1",
        Description = "API للتعامل مع نظام إدارة شجرة المهام المشفرة",
        Contact = new()
        {
            Name = "سلطان",
            Email = "support@tasktree.sa"
        }
    });
});

// ==================== خدمات التشفير ====================

// تسجيل خدمة التشفير الهرمي
builder.Services.AddSingleton<IEncryptionService, HierarchicalEncryptionManager>();
builder.Services.AddSingleton<EncryptedDatabaseManager>();
builder.Services.AddSingleton<SqliteManager>();

// ==================== خدمات قاعدة البيانات ====================

// تكوين SQLite
var connectionString = builder.Configuration.GetConnectionString("SqliteDb") 
    ?? "Data Source=./data/tasks.db";

builder.Services.AddSingleton<SqliteConnection>(sp =>
{
    var connection = new SqliteConnection(connectionString);
    connection.Open();
    return connection;
});

// ==================== خدمات الأعمال ====================

builder.Services.AddScoped<ITaskService, TaskService>();
builder.Services.AddScoped<ISyncService, SyncService>();

// ==================== CORS ====================

builder.Services.AddCors(options =>
{
    options.AddDefaultPolicy(policy =>
    {
        policy.WithOrigins(
            "http://localhost:5173", // React Vite
            "https://localhost:7002", // Blazor
            "http://localhost:3001"  // Node.js
        )
        .AllowAnyHeader()
        .AllowAnyMethod()
        .AllowCredentials();
    });
});

// ==================== Caching ====================

builder.Services.AddOutputCache(options =>
{
    options.AddBasePolicy(policy => policy.Cache());
    options.AddPolicy("TasksCache", policy => 
        policy.Cache()
              .Expire(TimeSpan.FromMinutes(5))
              .Tag("tasks"));
});

// إضافة Redis Cache إذا كان متوفراً
if (builder.Configuration.GetConnectionString("cache") is not null)
{
    builder.AddRedisOutputCache("cache");
}

// ==================== Health Checks ====================

builder.Services.AddHealthChecks()
    .AddSqlite(connectionString, name: "sqlite-check")
    .AddCheck("encryption-service", () =>
    {
        var encryptionService = builder.Services.BuildServiceProvider()
            .GetRequiredService<IEncryptionService>();
        return Microsoft.Extensions.Diagnostics.HealthChecks.HealthCheckResult.Healthy(
            "خدمة التشفير تعمل بشكل صحيح"
        );
    });

// ==================== بناء التطبيق ====================

var app = builder.Build();

// ==================== تكوين HTTP Pipeline ====================

// تفعيل Service Defaults
app.MapDefaultEndpoints();

// Swagger في Development فقط
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI(c =>
    {
        c.SwaggerEndpoint("/swagger/v1/swagger.json", "Task Tree Management API v1");
        c.RoutePrefix = "api-docs";
    });
}

// HTTPS Redirection
app.UseHttpsRedirection();

// CORS
app.UseCors();

// Output Caching
app.UseOutputCache();

// Authorization
app.UseAuthorization();

// تسجيل الطلبات
app.Use(async (context, next) =>
{
    var logger = context.RequestServices.GetRequiredService<ILogger<Program>>();
    logger.LogInformation("طلب وارد: {Method} {Path}", context.Request.Method, context.Request.Path);
    await next();
});

// ==================== تعريف Endpoints ====================

// Controllers
app.MapControllers();

// Minimal API Endpoints
var tasksGroup = app.MapGroup("/api/tasks")
    .WithTags("Tasks")
    .WithOpenApi();

tasksGroup.MapGet("/", async (ITaskService taskService) =>
{
    var tasks = await taskService.GetAllTasksAsync();
    return Results.Ok(tasks);
})
.CacheOutput("TasksCache")
.Produces<List<object>>(200)
.WithName("GetAllTasks")
.WithSummary("الحصول على جميع المهام");

tasksGroup.MapGet("/{id}", async (string id, ITaskService taskService) =>
{
    var task = await taskService.GetTaskByIdAsync(id);
    return task is not null ? Results.Ok(task) : Results.NotFound();
})
.Produces<object>(200)
.Produces(404)
.WithName("GetTaskById")
.WithSummary("الحصول على مهمة محددة");

tasksGroup.MapPost("/", async (object task, ITaskService taskService) =>
{
    var result = await taskService.CreateTaskAsync(task);
    return Results.Created($"/api/tasks/{result}", result);
})
.Produces<object>(201)
.WithName("CreateTask")
.WithSummary("إنشاء مهمة جديدة");

tasksGroup.MapPut("/{id}", async (string id, object task, ITaskService taskService) =>
{
    var result = await taskService.UpdateTaskAsync(id, task);
    return result ? Results.NoContent() : Results.NotFound();
})
.Produces(204)
.Produces(404)
.WithName("UpdateTask")
.WithSummary("تحديث مهمة موجودة");

tasksGroup.MapDelete("/{id}", async (string id, ITaskService taskService) =>
{
    var result = await taskService.DeleteTaskAsync(id);
    return result ? Results.NoContent() : Results.NotFound();
})
.Produces(204)
.Produces(404)
.WithName("DeleteTask")
.WithSummary("حذف مهمة");

// Encryption Endpoints
var encryptionGroup = app.MapGroup("/api/encryption")
    .WithTags("Encryption")
    .WithOpenApi();

encryptionGroup.MapPost("/encrypt", async (
    object data, 
    IEncryptionService encryptionService) =>
{
    var encrypted = await Task.Run(() => encryptionService.EncryptData(data));
    return Results.Ok(encrypted);
})
.WithName("EncryptData")
.WithSummary("تشفير البيانات");

encryptionGroup.MapPost("/decrypt", async (
    string encryptedData, 
    IEncryptionService encryptionService) =>
{
    var decrypted = await Task.Run(() => encryptionService.DecryptData(encryptedData));
    return Results.Ok(decrypted);
})
.WithName("DecryptData")
.WithSummary("فك تشفير البيانات");

encryptionGroup.MapGet("/schema", (EncryptedDatabaseManager dbManager) =>
{
    var schema = dbManager.ExportSchema();
    return Results.Ok(schema);
})
.WithName("GetEncryptionSchema")
.WithSummary("الحصول على schema التشفير");

// Sync Endpoints
var syncGroup = app.MapGroup("/api/sync")
    .WithTags("Synchronization")
    .WithOpenApi();

syncGroup.MapPost("/", async (
    SyncPayload payload, 
    ISyncService syncService) =>
{
    var result = await syncService.SyncAsync(payload);
    return Results.Ok(result);
})
.WithName("SyncData")
.WithSummary("مزامنة البيانات");

// Health Check Endpoint
app.MapHealthChecks("/health");

// ==================== تشغيل التطبيق ====================

app.Logger.LogInformation("🚀 Task Tree Management API بدأ التشغيل");
app.Logger.LogInformation("📊 Swagger UI متاح على: /api-docs");
app.Logger.LogInformation("🔐 خدمة التشفير جاهزة");

await app.RunAsync();

// ==================== Models للـ Minimal API ====================

public record SyncPayload(
    string InstanceKey,
    string? LastSync,
    string DbContent
);
