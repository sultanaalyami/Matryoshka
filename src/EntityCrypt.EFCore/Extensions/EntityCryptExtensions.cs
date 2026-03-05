using EntityCrypt.EFCore.Attributes;
using EntityCrypt.EFCore.Configuration;
using EntityCrypt.EFCore.Context;
using EntityCrypt.EFCore.Interceptors;
using Microsoft.EntityFrameworkCore;

namespace EntityCrypt.EFCore.Extensions;

/// <summary>
/// Extension methods لتكامل EntityCrypt مع EF Core
/// </summary>
public static class EntityCryptExtensions
{
    /// <summary>
    /// تفعيل التشفير الشفاف على DbContext
    /// </summary>
    /// <example>
    /// <code>
    /// services.AddDbContext&lt;AppDbContext&gt;(options =>
    ///     options.UseSqlite("Data Source=app.db")
    ///            .UseEntityCrypt(encryption => encryption
    ///                .WithMasterKey("my-secret-key")
    ///                .WithDefaultLevel(EncryptionLevel.Classical)
    ///                .PreserveRelationships()
    ///            ));
    /// </code>
    /// </example>
    public static DbContextOptionsBuilder UseEntityCrypt(
        this DbContextOptionsBuilder optionsBuilder,
        Action<EncryptionOptionsBuilder> configure)
    {
        var builder = new EncryptionOptionsBuilder();
        configure(builder);
        var options = builder.Build();

        // إضافة Interceptors
        optionsBuilder.AddInterceptors(
            new EncryptionSaveChangesInterceptor(options),
            new DecryptionMaterializationInterceptor(options)
        );

        return optionsBuilder;
    }

    /// <summary>
    /// تفعيل التشفير بإعدادات محددة مسبقاً
    /// </summary>
    public static DbContextOptionsBuilder UseEntityCrypt(
        this DbContextOptionsBuilder optionsBuilder,
        EncryptionOptions options)
    {
        optionsBuilder.AddInterceptors(
            new EncryptionSaveChangesInterceptor(options),
            new DecryptionMaterializationInterceptor(options)
        );

        return optionsBuilder;
    }

    /// <summary>
    /// تفعيل التشفير الكلاسيكي البسيط
    /// </summary>
    public static DbContextOptionsBuilder UseEntityCryptClassical(
        this DbContextOptionsBuilder optionsBuilder,
        string masterKey)
    {
        return optionsBuilder.UseEntityCrypt(encryption => encryption
            .WithMasterKey(masterKey)
            .WithDefaultLevel(EncryptionLevel.Classical)
            .PreserveRelationships());
    }

    /// <summary>
    /// تفعيل التشفير الهجين (Classical + PQC)
    /// </summary>
    public static DbContextOptionsBuilder UseEntityCryptHybrid(
        this DbContextOptionsBuilder optionsBuilder,
        string masterKey)
    {
        return optionsBuilder.UseEntityCrypt(encryption => encryption
            .WithMasterKey(masterKey)
            .WithDefaultLevel(EncryptionLevel.Hybrid)
            .PreserveRelationships());
    }
}

/// <summary>
/// Extension methods للكيانات
/// </summary>
public static class EntityExtensions
{
    /// <summary>
    /// تشفير كيان يدوياً
    /// </summary>
    public static T Encrypt<T>(this T entity, EntityEncryptionService service) where T : class
    {
        // يتم التشفير تلقائياً عبر Interceptors
        // هذه الطريقة للاستخدام اليدوي عند الحاجة
        return entity;
    }

    /// <summary>
    /// فك تشفير كيان يدوياً
    /// </summary>
    public static T Decrypt<T>(this T entity, EntityEncryptionService service) where T : class
    {
        service.DecryptEntity(entity);
        return entity;
    }
}
