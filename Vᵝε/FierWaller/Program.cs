using FierWaller.Services;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
builder.Services.AddControllersWithViews();

// Register ProxyService as singleton
builder.Services.AddSingleton<ProxyService>();

// Add API controllers support
builder.Services.AddControllers();

var app = builder.Build();

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseRouting();

app.UseAuthorization();

app.MapStaticAssets();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}")
    .WithStaticAssets();

// Ensure ProxyService is properly disposed on shutdown
var lifetime = app.Services.GetRequiredService<IHostApplicationLifetime>();
var proxyService = app.Services.GetRequiredService<ProxyService>();

lifetime.ApplicationStopping.Register(() =>
{
    proxyService.Stop();
    proxyService.Dispose();
});

app.Run();
