using Cepha.IdentityServer.Models;

namespace Cepha.IdentityServer.Stores;

public interface IClientStore
{
    Task<OAuthClient?> FindByIdAsync(string clientId, CancellationToken ct = default);
    Task<IReadOnlyList<OAuthClient>> GetAllActiveAsync(CancellationToken ct = default);
    Task CreateAsync(OAuthClient client, CancellationToken ct = default);
    Task UpdateAsync(OAuthClient client, CancellationToken ct = default);
    Task DeleteAsync(string clientId, CancellationToken ct = default);
    Task<bool> ValidateSecretAsync(string clientId, string secret, CancellationToken ct = default);
}

public interface IGrantStore
{
    Task<PersistedGrant?> FindByIdAsync(string id, CancellationToken ct = default);
    Task<IReadOnlyList<PersistedGrant>> FindBySubjectAsync(string subjectId, CancellationToken ct = default);
    Task<IReadOnlyList<PersistedGrant>> FindByFamilyAsync(string familyId, CancellationToken ct = default);
    Task CreateAsync(PersistedGrant grant, CancellationToken ct = default);
    Task RevokeAsync(string id, string reason, CancellationToken ct = default);
    Task RevokeFamilyAsync(string familyId, string reason, CancellationToken ct = default);
    Task CleanupExpiredAsync(CancellationToken ct = default);
}

public interface IAuthorizationCodeStore
{
    Task CreateAsync(AuthorizationCode code, CancellationToken ct = default);
    Task<AuthorizationCode?> ConsumeAsync(string code, CancellationToken ct = default);
    Task CleanupExpiredAsync(CancellationToken ct = default);
}

public interface IConsentStore
{
    Task<UserConsent?> FindAsync(string subjectId, string clientId, CancellationToken ct = default);
    Task CreateOrUpdateAsync(UserConsent consent, CancellationToken ct = default);
    Task RevokeAsync(string subjectId, string clientId, CancellationToken ct = default);
}

public interface IPassKeyStore
{
    Task<PassKeyCredential?> FindByIdAsync(string credentialId, CancellationToken ct = default);
    Task<IReadOnlyList<PassKeyCredential>> FindByUserAsync(string userId, CancellationToken ct = default);
    Task CreateAsync(PassKeyCredential credential, CancellationToken ct = default);
    Task UpdateSignCountAsync(string credentialId, uint newCount, CancellationToken ct = default);
    Task DeactivateAsync(string credentialId, CancellationToken ct = default);
}

public interface ITotpStore
{
    Task<TotpDevice?> FindActiveByUserAsync(string userId, CancellationToken ct = default);
    Task CreateAsync(TotpDevice device, CancellationToken ct = default);
    Task VerifyDeviceAsync(string deviceId, CancellationToken ct = default);
    Task DeactivateAsync(string deviceId, CancellationToken ct = default);
    Task<IReadOnlyList<RecoveryCode>> GetUnusedCodesAsync(string userId, CancellationToken ct = default);
    Task CreateRecoveryCodesAsync(IEnumerable<RecoveryCode> codes, CancellationToken ct = default);
    Task<bool> ConsumeRecoveryCodeAsync(string userId, string codeHash, CancellationToken ct = default);
}

public interface IAuditStore
{
    Task AppendAsync(AuditEntry entry, CancellationToken ct = default);
    Task<IReadOnlyList<AuditEntry>> GetRecentAsync(int count, CancellationToken ct = default);
    Task<bool> VerifyChainIntegrityAsync(CancellationToken ct = default);
}

public interface ICertificateStore
{
    Task<IssuedCertificate?> FindByIdAsync(string certificateId, CancellationToken ct = default);
    Task<IReadOnlyList<IssuedCertificate>> FindBySubjectAsync(string issuedTo, CancellationToken ct = default);
    Task CreateAsync(IssuedCertificate certificate, CancellationToken ct = default);
    Task RevokeAsync(string certificateId, string reason, CancellationToken ct = default);
    Task<bool> IsValidAsync(string certificateId, CancellationToken ct = default);
}
