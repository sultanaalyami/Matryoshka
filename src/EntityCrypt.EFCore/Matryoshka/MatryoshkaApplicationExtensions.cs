using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;

namespace EntityCrypt.EFCore.Matryoshka;

/// <summary>
/// Extension methods لتسجيل Matryoshka في ASP.NET Core pipeline.
/// 
/// <example>
/// <code>
/// // في ConfigureServices:
/// builder.Services.AddMatryoshkaDeveloperPage();
/// 
/// // في Pipeline (Development فقط):
/// app.UseMatryoshka();
/// app.UseMigrationsEndPoint();
/// </code>
/// </example>
/// </summary>
public static class MatryoshkaApplicationExtensions
{
    /// <summary>
    /// تسجيل فلتر صفحة المطور الذي يستبدل صفحة خطأ EF Core بمعالج Matryoshka المؤسسي.
    /// يجب استدعاؤه <b>قبل</b> <c>AddDatabaseDeveloperPageExceptionFilter()</c>.
    /// </summary>
    public static IServiceCollection AddMatryoshkaDeveloperPage(this IServiceCollection services)
    {
        services.AddSingleton<IDeveloperPageExceptionFilter, MatryoshkaDeveloperPageFilter>();
        return services;
    }

    /// <summary>
    /// تسجيل API endpoints لمعالج الهجرات المؤسسي.
    /// يُضيف <c>/__matryoshka/api/*</c> لفحص وتنفيذ ونسخ احتياطي للبيانات.
    /// </summary>
    public static IApplicationBuilder UseMatryoshka(this IApplicationBuilder app)
    {
        // API: فحص قواعد البيانات الموجودة
        app.Map("/__matryoshka/api/scan", a => a.Run(MatryoshkaMigrationApi.HandleScan));

        // API: التحقق من المفتاح القديم
        app.Map("/__matryoshka/api/validate-key", a => a.Run(MatryoshkaMigrationApi.HandleValidateKey));

        // API: نسخ احتياطي
        app.Map("/__matryoshka/api/backup", a => a.Run(MatryoshkaMigrationApi.HandleBackup));

        // API: تطبيق الهجرات
        app.Map("/__matryoshka/api/apply-migrations", a => a.Run(MatryoshkaMigrationApi.HandleApplyMigrations));

        // API: نقل البيانات (تدوير المفاتيح)
        app.Map("/__matryoshka/api/rotate-data", a => a.Run(MatryoshkaMigrationApi.HandleRotateData));

        // API: ختم بصمة المفتاح على قواعد البيانات القديمة
        app.Map("/__matryoshka/api/stamp-legacy", a => a.Run(MatryoshkaMigrationApi.HandleStampLegacy));

        return app;
    }
}
