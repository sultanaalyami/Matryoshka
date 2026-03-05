using Gateway.API.Services;

var builder = WebApplication.CreateBuilder(args);

// ═══════════════════════════════════════════════════════════════
//  Configuration
// ═══════════════════════════════════════════════════════════════

builder.Services.Configure<BackendEndpoints>(
    builder.Configuration.GetSection("BackendEndpoints"));

// ═══════════════════════════════════════════════════════════════
//  Controllers & Swagger
// ═══════════════════════════════════════════════════════════════

builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

// ═══════════════════════════════════════════════════════════════
//  Memory Cache
// ═══════════════════════════════════════════════════════════════

builder.Services.AddMemoryCache();

// ═══════════════════════════════════════════════════════════════
//  HTTP Client Factory
// ═══════════════════════════════════════════════════════════════

builder.Services.AddHttpClient("Backend", client =>
{
    client.Timeout = TimeSpan.FromSeconds(30);
    client.DefaultRequestHeaders.Add("User-Agent", "GatewayAPI/1.0");
});

// ═══════════════════════════════════════════════════════════════
//  Gateway Services
// ═══════════════════════════════════════════════════════════════

// Singletons
builder.Services.AddSingleton<ISseConnectionManager, SseConnectionManager>();
builder.Services.AddSingleton<BackendEndpoints>(sp =>
{
    var config = builder.Configuration.GetSection("BackendEndpoints");
    return new BackendEndpoints
    {
        DefaultServiceUrl = config["DefaultServiceUrl"] ?? "http://localhost:7071",
        UsersServiceUrl = config["UsersServiceUrl"] ?? "http://localhost:7071",
        DataServiceUrl = config["DataServiceUrl"] ?? "http://localhost:7071",
        AuthServiceUrl = config["AuthServiceUrl"] ?? "http://localhost:7071",
        DefaultRegion = config["DefaultRegion"] ?? "Default"
    };
});

// Scoped
builder.Services.AddScoped<ICacheService, MemoryCacheService>();
builder.Services.AddScoped<IBackendProxyService, BackendProxyService>();
builder.Services.AddScoped<IGatewayOrchestrator, GatewayOrchestrator>();

// ═══════════════════════════════════════════════════════════════
//  CORS
// ═══════════════════════════════════════════════════════════════

builder.Services.AddCors(options =>
{
    options.AddDefaultPolicy(policy =>
    {
        policy.AllowAnyOrigin()
              .AllowAnyHeader()
              .AllowAnyMethod();
    });
});

// ═══════════════════════════════════════════════════════════════
//  Logging
// ═══════════════════════════════════════════════════════════════

builder.Logging.ClearProviders();
builder.Logging.AddConsole();
builder.Logging.AddDebug();

// ═══════════════════════════════════════════════════════════════
//  Build App
// ═══════════════════════════════════════════════════════════════

var app = builder.Build();

// ═══════════════════════════════════════════════════════════════
//  Middleware Pipeline
// ═══════════════════════════════════════════════════════════════

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI(c =>
    {
        c.SwaggerEndpoint("/swagger/v1/swagger.json", "Gateway API v1");
        c.RoutePrefix = string.Empty; // Swagger at root
    });
}

app.UseHttpsRedirection();
app.UseCors();

app.MapControllers();

// ═══════════════════════════════════════════════════════════════
//  Startup Banner
// ═══════════════════════════════════════════════════════════════

app.Lifetime.ApplicationStarted.Register(() =>
{
    var logger = app.Services.GetRequiredService<ILogger<Program>>();
    logger.LogInformation("═══════════════════════════════════════════════════════════════");
    logger.LogInformation("  🚀 Gateway API Started");
    logger.LogInformation("═══════════════════════════════════════════════════════════════");
    logger.LogInformation("  📍 Proxy: /api/gateway/proxy");
    logger.LogInformation("  📡 SSE Connect: /api/gateway/sse/connect");
    logger.LogInformation("  📤 SSE Send: /api/gateway/sse/send");
    logger.LogInformation("  ❤️  Health: /api/gateway/health");
    logger.LogInformation("  📊 Metrics: /api/gateway/metrics");
    logger.LogInformation("═══════════════════════════════════════════════════════════════");
});

app.Run();
