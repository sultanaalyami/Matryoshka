using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata.Conventions.Infrastructure;
using Microsoft.Extensions.DependencyInjection;

namespace EntityCrypt.EFCore.Matryoshka;

/// <summary>
/// نقطة الدخول الرئيسية لـ Matryoshka.
/// <example>
/// الاستخدام البسيط (سطر واحد — كل شيء تلقائي):
/// <code>
/// builder.Services.AddDbContext&lt;AppDbContext&gt;(options =>
///     options.UseSqlServer(connectionString)
///            .UseMatryoshka("my-secret-key"));
/// // قاعدة البيانات: matryoshka_{hash} — مُشتقة تلقائياً من المفتاح
/// // تغيير المفتاح = قاعدة بيانات جديدة تلقائياً
/// </code>
/// 
/// الاستخدام المتقدم مع خيارات:
/// <code>
/// builder.Services.AddDbContext&lt;AppDbContext&gt;(options =>
///     options.UseSqlServer(connectionString)
///            .UseMatryoshka("my-secret-key", m => m
///                .WithEncryptionType(MatryoshkaEncryptionType.AES256)
///                .EncryptTableNames()
///                .EncryptColumnNames()
///                .PreserveRelationships()
///                .Exclude&lt;AuditLog&gt;()
///                .ExcludeProperty&lt;User&gt;("UserName")
///            ));
/// </code>
/// </example>
/// </summary>
public static class MatryoshkaExtensions
{
    /// <summary>
    /// تفعيل تشفير Matryoshka الشفاف الكامل لقاعدة البيانات.
    /// يشفّر أسماء الجداول، أسماء الأعمدة، وقيم الحقول تلقائياً.
    /// </summary>
    /// <param name="optionsBuilder">EF Core options builder</param>
    /// <param name="masterKey">المفتاح الرئيسي للتشفير (يجب حفظه بأمان)</param>
    /// <param name="configure">إعدادات إضافية اختيارية</param>
    /// <returns>نفس الـ builder للتسلسل</returns>
    public static DbContextOptionsBuilder UseMatryoshka(
        this DbContextOptionsBuilder optionsBuilder,
        string masterKey,
        Action<MatryoshkaOptionsBuilder>? configure = null)
    {
        if (string.IsNullOrWhiteSpace(masterKey))
            throw new ArgumentException("Matryoshka master key cannot be null or empty.", nameof(masterKey));

        var builder = new MatryoshkaOptionsBuilder(masterKey);
        configure?.Invoke(builder);
        var options = builder.Build();

        // اشتقاق اسم قاعدة البيانات من المفتاح تلقائياً (مفعّل دائماً)
        // مفتاح مختلف = قاعدة بيانات مختلفة = لا تعشيش تشفير أبداً
        ApplyKeyDerivedDatabase(optionsBuilder, masterKey);

        // كشف مزود قاعدة البيانات مبكراً من Extensions المسجلة مسبقاً
        // (مثل UseSqlServer/UseSqlite/UseNpgsql — تُستدعى دائماً قبل UseMatryoshka)
        var providerName = DetectProviderFromOptions(optionsBuilder.Options);
        options.ColumnTypeResolver = MatryoshkaColumnTypeResolver.FromProvider(providerName);

        // 1) تسجيل Convention Plugin لتشفير المخطط + ValueConverters لتشفير القيم
        var extension = new MatryoshkaDbContextOptionsExtension(options);
        ((IDbContextOptionsBuilderInfrastructure)optionsBuilder).AddOrUpdateExtension(extension);

        // 2) كتم تحذير PendingModelChangesWarning — ضروري لأن:
        //    - كل مفتاح ينتج أسماء مشفرة مختلفة (جداول/أعمدة)
        //    - EF Core يقارن النموذج الحالي بآخر هجرة فيرى "تغييرات معلّقة" (false positive)
        //    - Matryoshka يدير هذا السيناريو عبر Key-Derived Database Naming
        optionsBuilder.ConfigureWarnings(w =>
            w.Ignore(RelationalEventId.PendingModelChangesWarning));

        // 3) تحذير: كشف تغيير المفتاح أثناء بدء التشغيل أو الهجرات
        var derivedDbName = MatryoshkaKeyVault.DeriveDbName(masterKey);
        if (options.ShowMigrationWarnings)
        {
            PrintStartupBanner(derivedDbName);
        }

        return optionsBuilder;
    }

    /// <summary>
    /// طباعة بانر بدء التشغيل مع اسم قاعدة البيانات المُشتقة.
    /// </summary>
    private static void PrintStartupBanner(string derivedDbName)
    {
        Console.ForegroundColor = ConsoleColor.Cyan;
        Console.WriteLine($"  🔐 Matryoshka: Encryption ACTIVE → Database: {derivedDbName}");
        Console.ResetColor();
    }

    /// <summary>
    /// كشف مزود قاعدة البيانات من Extensions المسجلة في DbContextOptions.
    /// يعمل في وقت التشغيل ووقت التصميم (dotnet ef migrations).
    /// يبحث عن extensions المزودات (SqlServer, Sqlite, Npgsql...) وليس extensions البنية التحتية.
    /// </summary>
    private static string? DetectProviderFromOptions(IDbContextOptions contextOptions)
    {
        foreach (var ext in contextOptions.Extensions)
        {
            // كل مزود EF Core يسجّل Extension خاصة تنتهي بـ OptionsExtension
            // مثل: SqlServerOptionsExtension, SqliteOptionsExtension, NpgsqlOptionsExtension
            var typeName = ext.GetType().Name;
            if (typeName.EndsWith("OptionsExtension", StringComparison.Ordinal)
                && typeName != nameof(MatryoshkaDbContextOptionsExtension)
                && typeName != "CoreOptionsExtension"         // البنية التحتية
                && typeName != "RelationalOptionsExtension")  // البنية التحتية
            {
                return typeName; // SqlServerOptionsExtension → يحتوي "SqlServer"
            }
        }
        return null;
    }

    /// <summary>
    /// تعديل connection string في الذاكرة فقط لاستخدام اسم قاعدة بيانات مُشتق من المفتاح.
    /// لا يُعدّل أي ملف — كل شيء يحدث في الذاكرة أثناء بناء DbContext.
    /// 
    /// يعمل عبر Reflection على RelationalOptionsExtension.WithConnectionString()
    /// ثم AddOrUpdateExtension بالنوع الصحيح (SqlServerOptionsExtension, etc.)
    /// </summary>
    private static void ApplyKeyDerivedDatabase(DbContextOptionsBuilder optionsBuilder, string masterKey)
    {
        foreach (var ext in optionsBuilder.Options.Extensions.ToList())
        {
            var extType = ext.GetType();
            var typeName = extType.Name;
            if (!typeName.EndsWith("OptionsExtension", StringComparison.Ordinal)
                || typeName == "CoreOptionsExtension"
                || typeName == nameof(MatryoshkaDbContextOptionsExtension))
                continue;

            // استخراج connection string الحالي
            var connStr = ExtractConnectionString(ext);
            if (string.IsNullOrEmpty(connStr))
                continue;

            // اشتقاق connection string جديد باسم قاعدة بيانات مُشتقة من المفتاح
            var newConnStr = MatryoshkaKeyVault.ApplyDerivedDbName(connStr, masterKey);

            // استدعاء WithConnectionString عبر Reflection
            var withCsMethod = extType.GetMethod("WithConnectionString",
                System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance);

            if (withCsMethod == null) continue;

            var newExt = withCsMethod.Invoke(ext, [newConnStr])!;

            // استدعاء AddOrUpdateExtension<ConcreteType> بالنوع الصحيح عبر Reflection
            // هذا ضروري لأن EF Core يخزّن Extensions بالنوع المحدد
            var infrastructure = (IDbContextOptionsBuilderInfrastructure)optionsBuilder;
            var addMethod = typeof(IDbContextOptionsBuilderInfrastructure)
                .GetMethod(nameof(IDbContextOptionsBuilderInfrastructure.AddOrUpdateExtension))!
                .MakeGenericMethod(extType);
            addMethod.Invoke(infrastructure, [newExt]);
            return;
        }
    }

    /// <summary>
    /// استخراج connection string من Extension مزود EF Core عبر Reflection.
    /// </summary>
    private static string? ExtractConnectionString(IDbContextOptionsExtension ext)
    {
        var csProp = ext.GetType().GetProperty("ConnectionString",
            System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        return csProp?.GetValue(ext) as string;
    }
}
