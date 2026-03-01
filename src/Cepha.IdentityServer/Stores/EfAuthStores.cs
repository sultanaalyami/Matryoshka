using Cepha.IdentityServer.Models;

namespace Cepha.IdentityServer.Stores;

public class EfPassKeyStore : IPassKeyStore
{
    private readonly IdentityServerDbContext _db;
    public EfPassKeyStore(IdentityServerDbContext db) => _db = db;

    public async Task<PassKeyCredential?> FindByIdAsync(string credentialId, CancellationToken ct = default)
        => await _db.PassKeyCredentials.FindAsync([credentialId], ct);

    public async Task<IReadOnlyList<PassKeyCredential>> FindByUserAsync(string userId, CancellationToken ct = default)
        => await _db.PassKeyCredentials.Where(p => p.UserId == userId && p.IsActive).ToListAsync(ct);

    public async Task CreateAsync(PassKeyCredential credential, CancellationToken ct = default)
    {
        _db.PassKeyCredentials.Add(credential);
        await _db.SaveChangesAsync(ct);
    }

    public async Task UpdateSignCountAsync(string credentialId, uint newCount, CancellationToken ct = default)
    {
        var cred = await FindByIdAsync(credentialId, ct);
        if (cred != null)
        {
            cred.SignCount = newCount;
            cred.LastUsedAt = DateTime.UtcNow;
            await _db.SaveChangesAsync(ct);
        }
    }

    public async Task DeactivateAsync(string credentialId, CancellationToken ct = default)
    {
        var cred = await FindByIdAsync(credentialId, ct);
        if (cred != null)
        {
            cred.IsActive = false;
            await _db.SaveChangesAsync(ct);
        }
    }
}

public class EfTotpStore : ITotpStore
{
    private readonly IdentityServerDbContext _db;
    public EfTotpStore(IdentityServerDbContext db) => _db = db;

    public async Task<TotpDevice?> FindActiveByUserAsync(string userId, CancellationToken ct = default)
        => await _db.TotpDevices.FirstOrDefaultAsync(t => t.UserId == userId && t.IsActive, ct);

    public async Task CreateAsync(TotpDevice device, CancellationToken ct = default)
    {
        _db.TotpDevices.Add(device);
        await _db.SaveChangesAsync(ct);
    }

    public async Task VerifyDeviceAsync(string deviceId, CancellationToken ct = default)
    {
        var device = await _db.TotpDevices.FindAsync([deviceId], ct);
        if (device != null)
        {
            device.IsVerified = true;
            await _db.SaveChangesAsync(ct);
        }
    }

    public async Task DeactivateAsync(string deviceId, CancellationToken ct = default)
    {
        var device = await _db.TotpDevices.FindAsync([deviceId], ct);
        if (device != null)
        {
            device.IsActive = false;
            await _db.SaveChangesAsync(ct);
        }
    }

    public async Task<IReadOnlyList<RecoveryCode>> GetUnusedCodesAsync(string userId, CancellationToken ct = default)
        => await _db.RecoveryCodes.Where(r => r.UserId == userId && !r.IsUsed).ToListAsync(ct);

    public async Task CreateRecoveryCodesAsync(IEnumerable<RecoveryCode> codes, CancellationToken ct = default)
    {
        _db.RecoveryCodes.AddRange(codes);
        await _db.SaveChangesAsync(ct);
    }

    public async Task<bool> ConsumeRecoveryCodeAsync(string userId, string codeHash, CancellationToken ct = default)
    {
        var code = await _db.RecoveryCodes
            .FirstOrDefaultAsync(r => r.UserId == userId && r.CodeHash == codeHash && !r.IsUsed, ct);

        if (code == null) return false;

        code.IsUsed = true;
        code.UsedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync(ct);
        return true;
    }
}
