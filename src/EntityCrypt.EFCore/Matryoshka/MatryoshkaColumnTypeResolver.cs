namespace EntityCrypt.EFCore.Matryoshka;

/// <summary>
/// يحدد أنواع الأعمدة النصية المناسبة لكل مزود قاعدة بيانات.
/// Matryoshka تحوّل جميع القيم المشفرة إلى نصوص (Base64)،
/// لذا يجب استخدام النوع النصي الصحيح حسب المزود.
/// 
/// <para>المزودات المدعومة:</para>
/// <list type="bullet">
///   <item>SQL Server: nvarchar(450) / nvarchar(max)</item>
///   <item>SQLite: TEXT (نوع واحد مرن)</item>
///   <item>PostgreSQL: varchar(450) / text</item>
///   <item>MySQL/MariaDB: varchar(450) / longtext</item>
///   <item>Oracle: varchar2(450) / clob</item>
///   <item>افتراضي: varchar(450) / text</item>
/// </list>
/// </summary>
internal sealed class MatryoshkaColumnTypeResolver
{
    /// <summary>نوع العمود للحقول المفهرسة (محدود الطول للتوافق مع الفهارس)</summary>
    public string IndexedColumnType { get; }

    /// <summary>نوع العمود للحقول العادية (غير محدود الطول)</summary>
    public string MaxColumnType { get; }

    /// <summary>اسم المزود المكتشف</summary>
    public string ProviderName { get; }

    private MatryoshkaColumnTypeResolver(string providerName, string indexedColumnType, string maxColumnType)
    {
        ProviderName = providerName;
        IndexedColumnType = indexedColumnType;
        MaxColumnType = maxColumnType;
    }

    /// <summary>
    /// إنشاء resolver مناسب بناءً على اسم assembly مزود EF Core.
    /// يُستدعى تلقائياً من <see cref="MatryoshkaConventionSetPlugin"/>.
    /// </summary>
    internal static MatryoshkaColumnTypeResolver FromProvider(string? providerAssemblyName)
    {
        // كشف المزود من اسم الـ assembly
        var provider = (providerAssemblyName ?? string.Empty).ToLowerInvariant();

        return provider switch
        {
            _ when provider.Contains("sqlite")
                => new("SQLite", "TEXT", "TEXT"),

            _ when provider.Contains("sqlserver") || provider.Contains("mssql")
                => new("SqlServer", "nvarchar(450)", "nvarchar(max)"),

            _ when provider.Contains("npgsql") || provider.Contains("postgres")
                => new("PostgreSQL", "varchar(450)", "text"),

            _ when provider.Contains("mysql") || provider.Contains("mariadb") || provider.Contains("pomelo")
                => new("MySQL", "varchar(450)", "longtext"),

            _ when provider.Contains("oracle")
                => new("Oracle", "varchar2(450)", "clob"),

            // افتراضي آمن يعمل مع أغلب المزودات
            _ => new("Generic", "varchar(450)", "text")
        };
    }
}
