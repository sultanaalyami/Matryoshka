using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata.Conventions.Infrastructure;
using Microsoft.Extensions.DependencyInjection;

namespace EntityCrypt.EFCore.Matryoshka;

/// <summary>
/// EF Core Extension يسجّل خدمات Matryoshka في DI الخاص بـ EF Core.
/// هذا ضروري لإضافة Convention Plugin الذي يعدّل أسماء الجداول والأعمدة.
/// </summary>
internal sealed class MatryoshkaDbContextOptionsExtension : IDbContextOptionsExtension
{
    private readonly MatryoshkaOptions _options;

    public MatryoshkaDbContextOptionsExtension(MatryoshkaOptions options)
    {
        _options = options;
    }

    /// <summary>إعدادات Matryoshka — يُستخدم لاستخراج المفتاح عند ختم بصمة الإثبات.</summary>
    internal MatryoshkaOptions Options => _options;

    public DbContextOptionsExtensionInfo Info => new MatryoshkaExtensionInfo(this);

    public void ApplyServices(IServiceCollection services)
    {
        // تسجيل Convention Plugin كـ Singleton — لا يحتاج DI (المزود مكتشف مسبقاً)
        services.AddSingleton<IConventionSetPlugin>(new MatryoshkaConventionSetPlugin(_options));
    }

    public void Validate(IDbContextOptions options)
    {
        // التحقق من الإعدادات
        if (string.IsNullOrWhiteSpace(_options.MasterKey))
        {
            throw new InvalidOperationException(
                "Matryoshka: Master key is required. Call UseMatryoshka(\"your-key\").");
        }
    }

    private sealed class MatryoshkaExtensionInfo : DbContextOptionsExtensionInfo
    {
        public MatryoshkaExtensionInfo(IDbContextOptionsExtension extension) : base(extension) { }

        public override bool IsDatabaseProvider => false;

        public override string LogFragment => "Matryoshka Encryption ";

        public override int GetServiceProviderHashCode() =>
            ((MatryoshkaDbContextOptionsExtension)Extension)._options.MasterKey.GetHashCode();

        public override bool ShouldUseSameServiceProvider(DbContextOptionsExtensionInfo other) =>
            other is MatryoshkaExtensionInfo otherInfo &&
            ((MatryoshkaDbContextOptionsExtension)otherInfo.Extension)._options.MasterKey ==
            ((MatryoshkaDbContextOptionsExtension)Extension)._options.MasterKey;

        public override void PopulateDebugInfo(IDictionary<string, string> debugInfo)
        {
            var ext = (MatryoshkaDbContextOptionsExtension)Extension;
            debugInfo["Matryoshka:Enabled"] = "true";
            debugInfo["Matryoshka:EncryptTableNames"] = ext._options.EncryptTableNames.ToString();
            debugInfo["Matryoshka:EncryptColumnNames"] = ext._options.EncryptColumnNames.ToString();
            debugInfo["Matryoshka:EncryptValues"] = ext._options.EncryptValues.ToString();
            debugInfo["Matryoshka:EncryptionType"] = ext._options.DefaultEncryptionType.ToString();
        }
    }
}
