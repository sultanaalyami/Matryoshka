using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;
using Microsoft.EntityFrameworkCore;
using WasmMvcRuntime.Client;
using WasmMvcRuntime.Client.Data;
using WasmMvcRuntime.Client.Repositories;
using WasmMvcRuntime.Client.Services;
using WasmMvcRuntime.Abstractions;
using WasmMvcRuntime.Core;
using WasmMvcRuntime.Identity.Services;
using EntityCrypt.EFCore.Extensions;
using EntityCrypt.EFCore.Attributes;

var builder = WebAssemblyHostBuilder.CreateDefault(args);
builder.RootComponents.Add<App>("#app");
builder.RootComponents.Add<HeadOutlet>("head::after");

// ✅ HttpClient with timeout
builder.Services.AddScoped(sp => new HttpClient 
{ 
    BaseAddress = new Uri(builder.HostEnvironment.BaseAddress),
    Timeout = TimeSpan.FromSeconds(30)
});

// 🔐 DbContext مع تشفير شفاف - EntityCrypt
builder.Services.AddDbContext<ApplicationDbContext>(options =>
{
    options.UseSqlite("Data Source=encrypted_wasmapp.db")
           .UseEntityCrypt(encryption => encryption
               .WithMasterKey("WasmMvcRuntime-2025-SecretKey-ChangeInProduction!")
               .WithDefaultLevel(EncryptionLevel.Classical)
               .PreserveRelationships()
               .EncryptTableNames(false)  // لا نشفر أسماء الجداول (للتبسيط)
               .EncryptFieldNames(false)  // لا نشفر أسماء الأعمدة (للتبسيط)
           )
           .EnableSensitiveDataLogging(false)
           .EnableDetailedErrors(false)
           .UseQueryTrackingBehavior(QueryTrackingBehavior.NoTrackingWithIdentityResolution);
}, ServiceLifetime.Scoped);

// Register ApplicationDbContext as DbContext
builder.Services.AddScoped<DbContext>(sp => sp.GetRequiredService<ApplicationDbContext>());

// ✅ Repositories - Scoped (تحتاج DbContext)
builder.Services.AddScoped<IWeatherRepository, WeatherRepository>();
builder.Services.AddScoped<ICityRepository, CityRepository>();

// ✅ Database services - Scoped
builder.Services.AddScoped<DatabaseInitializationService>();
builder.Services.AddScoped<DatabaseManagementService>();

// ✅ Session Storage Service - Scoped
builder.Services.AddScoped<ISessionStorageService, SessionStorageService>();

// ✅ Identity services - Singleton (stateless)
builder.Services.AddSingleton<IPasswordHasher, PasswordHasher>();

// ✅ Identity managers - Scoped (يحتاجون DbContext)
builder.Services.AddScoped<IUserManager, UserManager>();
builder.Services.AddScoped<IRoleManager, RoleManager>();
builder.Services.AddScoped<ISignInManager, SignInManager>();

// ✅ Account API Service - Scoped
builder.Services.AddScoped<AccountApiService>();

// ✅ Authentication state - Scoped
builder.Services.AddScoped<IdentityAuthenticationStateProvider>();
builder.Services.AddScoped<Microsoft.AspNetCore.Components.Authorization.AuthenticationStateProvider>(
    sp => sp.GetRequiredService<IdentityAuthenticationStateProvider>());

// ✅ Authorization - Singleton
builder.Services.AddAuthorizationCore();

// ✅ MVC Engine - Singleton
builder.Services.AddSingleton<IMvcEngine, MvcEngine>();

var app = builder.Build();

// 🔐 تهيئة قاعدة البيانات المشفرة عند بدء التشغيل
using (var scope = app.Services.CreateScope())
{
    var dbInit = scope.ServiceProvider.GetRequiredService<DatabaseInitializationService>();
    await dbInit.InitializeAsync();
}

await app.RunAsync();
