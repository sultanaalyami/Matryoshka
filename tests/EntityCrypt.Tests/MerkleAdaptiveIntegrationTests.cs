using EntityCrypt.EFCore.Context;
using EntityCrypt.EFCore.Security;
using EntityCrypt.EFCore.Attributes;
using Xunit;

namespace EntityCrypt.Tests;

/// <summary>
/// اختبارات التكامل بين AdaptiveEncryptionService و MerkleKeyTree
/// </summary>
public sealed class MerkleAdaptiveIntegrationTests
{
    [Fact]
    public void AdaptiveEncryption_WithMerkleConsensus_ShouldWork()
    {
        // Arrange
        var options = new AdaptiveEncryptionOptions
        {
            DefaultLevel = EncryptionLevel.Classical,
            EnableMerkleConsensus = true,
            VbeParameters = VbeParameters.Kyber512
        };

        using var service = new AdaptiveEncryptionService(options);

        // Act
        var dbKey = service.RegisterDatabase("test-db");
        var encrypted = service.EncryptSmart("admin", typeof(User), "UserName", typeof(string));

        // Assert
        Assert.True(encrypted.Success);
        Assert.NotNull(encrypted.MerkleRootHash);
        Assert.NotNull(dbKey);
    }

    [Fact]
    public void Consensus_ShouldBe_VerifiedBeforeEncryption()
    {
        // Arrange
        var options = new AdaptiveEncryptionOptions
        {
            EnableMerkleConsensus = true,
            RequireConsensusForOperations = true,
            VbeParameters = VbeParameters.Kyber512
        };

        using var service = new AdaptiveEncryptionService(options);
        service.RegisterDatabase("db1");

        // Act
        var result = service.EncryptSmart("test", typeof(User), "UserName", typeof(string));

        // Assert
        Assert.True(result.Success);
        Assert.NotNull(service.LastConsensusCheck);
        Assert.True(service.LastConsensusCheck.IsValid);
    }

    [Fact]
    public void MultipleEncryptions_ShouldMaintainConsensus()
    {
        // Arrange
        var options = new AdaptiveEncryptionOptions
        {
            EnableMerkleConsensus = true,
            VbeParameters = VbeParameters.Kyber512
        };

        using var service = new AdaptiveEncryptionService(options);
        service.RegisterDatabase("test-db");

        // Act
        var results = new List<EncryptionResult>();
        for (int i = 0; i < 100; i++)
        {
            results.Add(service.EncryptSmart($"value-{i}", typeof(User), "UserName", typeof(string)));
        }

        // Assert
        Assert.All(results, r => Assert.True(r.Success));
        Assert.True(service.LastConsensusCheck?.IsValid);
    }

    [Fact]
    public void RegisterDatabase_ShouldFail_WithoutMerkleEnabled()
    {
        // Arrange
        var options = new AdaptiveEncryptionOptions
        {
            EnableMerkleConsensus = false
        };

        using var service = new AdaptiveEncryptionService(options);

        // Act & Assert
        Assert.Throws<InvalidOperationException>(() => 
            service.RegisterDatabase("test-db"));
    }

    [Fact]
    public void EncryptAndDecrypt_WithMerkleConsensus_ShouldRoundTrip()
    {
        // Arrange
        var options = new AdaptiveEncryptionOptions
        {
            EnableMerkleConsensus = true,
            VbeParameters = VbeParameters.Kyber768
        };

        using var service = new AdaptiveEncryptionService(options);
        service.RegisterDatabase("test-db");

        var originalValue = "sensitive-data-123";

        // Act
        var encrypted = service.EncryptSmart(originalValue, typeof(User), "Email", typeof(string));
        var decrypted = service.DecryptSmart(encrypted.EncryptedValue!, typeof(User), "Email", typeof(string));

        // Assert
        Assert.True(encrypted.Success);
        Assert.True(decrypted.Success);
        Assert.Equal(originalValue, decrypted.Value);
        Assert.True(decrypted.IntegrityValid);
    }

    [Fact]
    public void SecurityLevel_ShouldMatch_VbeParameters()
    {
        // Arrange
        var kyber1024 = VbeParameters.Kyber1024;
        var options = new AdaptiveEncryptionOptions
        {
            EnableMerkleConsensus = true,
            VbeParameters = kyber1024
        };

        using var service = new AdaptiveEncryptionService(options);
        service.RegisterDatabase("high-security-db");

        // Act
        var consensus = service.LastConsensusCheck;

        // Assert
        Assert.NotNull(consensus);
        Assert.True(consensus.SecurityLevel >= 256);
    }

    [Fact]
    public void TamperDetection_ShouldEscalate_EvenWithMerkle()
    {
        // Arrange
        var options = new AdaptiveEncryptionOptions
        {
            EnableMerkleConsensus = true,
            TamperThreshold = 2
        };

        using var service = new AdaptiveEncryptionService(options);
        service.RegisterDatabase("test-db");

        var encrypted = service.EncryptSmart("test", typeof(User), "UserName", typeof(string));
        
        // Simulate tampered data
        var tamperedValue = "corrupted:" + encrypted.EncryptedValue;

        // Act
        var result1 = service.DecryptSmart(tamperedValue, typeof(User), "UserName", typeof(string));
        var result2 = service.DecryptSmart(tamperedValue, typeof(User), "UserName", typeof(string));
        var result3 = service.DecryptSmart(tamperedValue, typeof(User), "UserName", typeof(string));

        // Assert
        Assert.False(result1.Success || result1.IntegrityValid == false);
        var tamperAttempts = service.GetTamperAttempts();
        Assert.True(tamperAttempts.Count > 0);
    }

    [Fact]
    public void AuditLogs_ShouldInclude_ConsensusEvents()
    {
        // Arrange
        var options = new AdaptiveEncryptionOptions
        {
            EnableMerkleConsensus = true
        };

        using var service = new AdaptiveEncryptionService(options);
        service.RegisterDatabase("test-db");

        // Act
        service.EncryptSmart("test", typeof(User), "UserName", typeof(string));
        
        var logs = service.GetAuditLogs();

        // Assert
        Assert.NotEmpty(logs);
        Assert.Contains(logs, l => l.Action == AuditAction.Encrypt);
    }

    [Fact]
    public void Performance_EncryptionWithMerkle_ShouldBeAcceptable()
    {
        // Arrange
        var options = new AdaptiveEncryptionOptions
        {
            EnableMerkleConsensus = true,
            RequireConsensusForOperations = false // Skip consensus for performance test
        };

        using var service = new AdaptiveEncryptionService(options);
        service.RegisterDatabase("perf-test-db");

        var stopwatch = System.Diagnostics.Stopwatch.StartNew();

        // Act
        for (int i = 0; i < 1000; i++)
        {
            service.EncryptSmart($"test-{i}", typeof(User), "UserName", typeof(string));
        }

        stopwatch.Stop();

        // Assert
        var avgMs = stopwatch.ElapsedMilliseconds / 1000.0;
        Assert.True(avgMs < 5, $"Average encryption time: {avgMs:F2}ms (should be < 5ms)");
    }
}

// Test model
public class User
{
    public string UserName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
}
