using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace EntityCrypt.EFCore.Matryoshka;

/// <summary>
/// أداة فحص حالة الهجرات لـ Matryoshka.
/// تتحقق من وجود هجرات معلّقة وتُنبّه المطور.
/// </summary>
public static class MatryoshkaMigrationChecker
{
    /// <summary>
    /// فحص حالة الهجرات وطباعة التحذيرات.
    /// يمكن استدعاؤها يدوياً عند بدء التطبيق.
    /// <example>
    /// <code>
    /// var app = builder.Build();
    /// await MatryoshkaMigrationChecker.CheckAsync&lt;ApplicationDbContext&gt;(app.Services);
    /// </code>
    /// </example>
    /// </summary>
    public static async Task CheckAsync<TContext>(IServiceProvider serviceProvider,
        CancellationToken cancellationToken = default) where TContext : DbContext
    {
        try
        {
            using var scope = serviceProvider.CreateScope();
            var context = scope.ServiceProvider.GetRequiredService<TContext>();

            var pending = await context.Database.GetPendingMigrationsAsync(cancellationToken);
            var pendingList = pending.ToList();

            if (pendingList.Count > 0)
            {
                Console.ForegroundColor = ConsoleColor.Red;
                Console.WriteLine(
                    $"🔐 Matryoshka: {pendingList.Count} pending migration(s) for {typeof(TContext).Name}.");
                Console.WriteLine("   Run: dotnet ef migrations add MatryoshkaEncryption");
                Console.WriteLine("   Then: dotnet ef database update");
                Console.ResetColor();
            }
            else
            {
                Console.ForegroundColor = ConsoleColor.Green;
                Console.WriteLine(
                    $"🔐 Matryoshka: Database schema is up-to-date for {typeof(TContext).Name}.");
                Console.ResetColor();
            }
        }
        catch (Exception ex)
        {
            Console.ForegroundColor = ConsoleColor.Yellow;
            Console.WriteLine(
                $"🔐 Matryoshka: Could not check migration status for {typeof(TContext).Name}: {ex.Message}");
            Console.WriteLine("   Make sure to run: dotnet ef migrations add MatryoshkaEncryption && dotnet ef database update");
            Console.ResetColor();
        }
    }
}
