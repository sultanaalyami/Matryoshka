using EntityCrypt.EFCore.Configuration;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace EntityCrypt.EFCore.Interceptors;

/// <summary>
/// Interceptor للتشفير التلقائي عند الحفظ
/// </summary>
public sealed class EncryptionSaveChangesInterceptor : SaveChangesInterceptor
{
    private readonly EntityEncryptionService _encryptionService;

    public EncryptionSaveChangesInterceptor(EncryptionOptions options)
    {
        _encryptionService = new EntityEncryptionService(options);
    }

    public override InterceptionResult<int> SavingChanges(
        DbContextEventData eventData,
        InterceptionResult<int> result)
    {
        EncryptEntities(eventData.Context);
        return base.SavingChanges(eventData, result);
    }

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData,
        InterceptionResult<int> result,
        CancellationToken cancellationToken = default)
    {
        EncryptEntities(eventData.Context);
        return base.SavingChangesAsync(eventData, result, cancellationToken);
    }

    private void EncryptEntities(DbContext? context)
    {
        if (context == null)
            return;

        var entries = context.ChangeTracker.Entries()
            .Where(e => e.State == EntityState.Added || e.State == EntityState.Modified);

        foreach (var entry in entries)
        {
            _encryptionService.EncryptEntity(entry);
        }
    }
}

/// <summary>
/// Interceptor لفك التشفير التلقائي عند القراءة
/// </summary>
public sealed class DecryptionMaterializationInterceptor : IMaterializationInterceptor
{
    private readonly EntityEncryptionService _encryptionService;

    public DecryptionMaterializationInterceptor(EncryptionOptions options)
    {
        _encryptionService = new EntityEncryptionService(options);
    }

    public object InitializedInstance(
        MaterializationInterceptionData materializationData,
        object entity)
    {
        _encryptionService.DecryptEntity(entity);
        return entity;
    }

    public InterceptionResult<object> CreatingInstance(
        MaterializationInterceptionData materializationData,
        InterceptionResult<object> result)
    {
        return result;
    }

    public object CreatedInstance(
        MaterializationInterceptionData materializationData,
        object entity)
    {
        return entity;
    }

    public InterceptionResult<object> InitializingInstance(
        MaterializationInterceptionData materializationData,
        object entity,
        InterceptionResult<object> result)
    {
        return result;
    }
}
