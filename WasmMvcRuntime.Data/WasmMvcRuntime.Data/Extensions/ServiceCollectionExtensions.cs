using Microsoft.Extensions.DependencyInjection;
using WasmMvcRuntime.Data.Abstractions;
using WasmMvcRuntime.Data.Providers;
using WasmMvcRuntime.Data.Services;
using WasmMvcRuntime.Data.CloudProviders;
using EntityCrypt.EFCore.Attributes;

namespace WasmMvcRuntime.Data.Extensions;

/// <summary>
/// Service collection extensions for WasmMvcRuntime.Data
/// </summary>
public static class ServiceCollectionExtensions
{
    /// <summary>
    /// Add WasmMvcRuntime.Data services
    /// </summary>
    public static IServiceCollection AddWasmDataManagement(
        this IServiceCollection services,
        Action<DataManagementOptions>? configure = null)
    {
        var options = new DataManagementOptions();
        configure?.Invoke(options);

        // Register data provider
        if (options.DataProviderType != null)
        {
            services.AddScoped(typeof(IDataProvider), options.DataProviderType);
        }
        else
        {
            // Default to SQLite
            services.AddScoped<IDataProvider, SQLiteDataProvider>();
        }

        // Register SQLite configuration
        services.AddSingleton(options.SQLiteConfiguration ?? new SQLiteConfiguration());

        // Register secure SQLite configuration if provided
        if (options.SecureSQLiteConfiguration != null)
        {
            services.AddSingleton(options.SecureSQLiteConfiguration);
        }

        // Register backup service
        services.AddScoped<IBackupService>(sp =>
        {
            var dataProvider = sp.GetRequiredService<IDataProvider>();
            var cloudProviders = sp.GetServices<ICloudStorageProvider>();
            
            return new BackupService(
                dataProvider,
                cloudProviders,
                options.BackupDirectory ?? "backups"
            );
        });

        // Register cloud providers
        foreach (var cloudProviderType in options.CloudProviderTypes)
        {
            services.AddScoped(typeof(ICloudStorageProvider), cloudProviderType);
        }

        // Register OneDrive configuration if provided
        if (options.OneDriveConfiguration != null)
        {
            services.AddSingleton(options.OneDriveConfiguration);
        }

        return services;
    }

    /// <summary>
    /// Add SQLite data provider (without encryption)
    /// </summary>
    public static DataManagementOptions UseSQLite(
        this DataManagementOptions options,
        Action<SQLiteConfiguration>? configure = null)
    {
        var config = new SQLiteConfiguration();
        configure?.Invoke(config);
        
        options.DataProviderType = typeof(SQLiteDataProvider);
        options.SQLiteConfiguration = config;
        
        return options;
    }

    /// <summary>
    /// Add Secure SQLite data provider with transparent encryption
    /// إضافة مزود SQLite الآمن مع تشفير شفاف
    /// </summary>
    /// <example>
    /// <code>
    /// services.AddWasmDataManagement(options =>
    /// {
    ///     options.UseSecureSQLite(config =>
    ///     {
    ///         config.DatabasePath = "app.db";
    ///         config.EncryptionKey = Environment.GetEnvironmentVariable("ENCRYPTION_KEY") ?? "default-key";
    ///         config.DefaultLevel = EncryptionLevel.Classical;
    ///     });
    /// });
    /// </code>
    /// </example>
    public static DataManagementOptions UseSecureSQLite(
        this DataManagementOptions options,
        Action<SecureSQLiteConfiguration>? configure = null)
    {
        var config = new SecureSQLiteConfiguration();
        configure?.Invoke(config);
        
        options.DataProviderType = typeof(SecureSQLiteDataProvider);
        options.SecureSQLiteConfiguration = config;
        
        // Also set SQLite config for backward compatibility
        options.SQLiteConfiguration = new SQLiteConfiguration
        {
            DatabasePath = config.DatabasePath,
            EnableWAL = config.EnableWAL,
            BusyTimeout = config.BusyTimeout,
            ConnectionString = config.ConnectionString
        };
        
        return options;
    }

    /// <summary>
    /// Add Secure SQLite with Classical encryption (AES-256)
    /// إضافة SQLite آمن مع تشفير كلاسيكي (AES-256)
    /// </summary>
    public static DataManagementOptions UseClassicalEncryption(
        this DataManagementOptions options,
        string databasePath,
        string encryptionKey)
    {
        return options.UseSecureSQLite(config =>
        {
            config.DatabasePath = databasePath;
            config.EncryptionKey = encryptionKey;
            config.DefaultLevel = EncryptionLevel.Classical;
            config.EncryptTableNames = false;
            config.EncryptColumnNames = false;
            config.PreserveRelationships = true;
        });
    }

    /// <summary>
    /// Add Secure SQLite with Hybrid encryption (AES-256 + ML-KEM)
    /// إضافة SQLite آمن مع تشفير هجين (AES-256 + ML-KEM)
    /// </summary>
    public static DataManagementOptions UseHybridEncryption(
        this DataManagementOptions options,
        string databasePath,
        string encryptionKey)
    {
        return options.UseSecureSQLite(config =>
        {
            config.DatabasePath = databasePath;
            config.EncryptionKey = encryptionKey;
            config.DefaultLevel = EncryptionLevel.Hybrid;
            config.EncryptTableNames = false;
            config.EncryptColumnNames = false;
            config.PreserveRelationships = true;
        });
    }

    /// <summary>
    /// Add Secure SQLite with full schema encryption
    /// إضافة SQLite آمن مع تشفير schema كامل
    /// </summary>
    public static DataManagementOptions UseFullSchemaEncryption(
        this DataManagementOptions options,
        string databasePath,
        string encryptionKey,
        EncryptionLevel level = EncryptionLevel.Classical)
    {
        return options.UseSecureSQLite(config =>
        {
            config.DatabasePath = databasePath;
            config.EncryptionKey = encryptionKey;
            config.DefaultLevel = level;
            config.EncryptTableNames = true;
            config.EncryptColumnNames = true;
            config.PreserveRelationships = true;
        });
    }

    /// <summary>
    /// Add OneDrive cloud storage
    /// </summary>
    public static DataManagementOptions UseOneDrive(
        this DataManagementOptions options,
        Action<OneDriveConfiguration>? configure = null)
    {
        var config = new OneDriveConfiguration();
        configure?.Invoke(config);
        
        options.CloudProviderTypes.Add(typeof(OneDriveProvider));
        options.OneDriveConfiguration = config;
        
        return options;
    }

    /// <summary>
    /// Configure backup settings
    /// </summary>
    public static DataManagementOptions ConfigureBackup(
        this DataManagementOptions options,
        string backupDirectory)
    {
        options.BackupDirectory = backupDirectory;
        return options;
    }
}

/// <summary>
/// Data management configuration options
/// </summary>
public class DataManagementOptions
{
    public Type? DataProviderType { get; set; }
    public SQLiteConfiguration? SQLiteConfiguration { get; set; }
    public SecureSQLiteConfiguration? SecureSQLiteConfiguration { get; set; }
    public string? BackupDirectory { get; set; }
    public List<Type> CloudProviderTypes { get; set; } = new();
    public OneDriveConfiguration? OneDriveConfiguration { get; set; }
}
