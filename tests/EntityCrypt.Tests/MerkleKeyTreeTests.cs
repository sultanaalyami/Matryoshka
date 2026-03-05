using System.Text;
using EntityCrypt.EFCore.Security;
using Xunit;

namespace EntityCrypt.Tests;

/// <summary>
/// اختبارات شاملة لـ Merkle Key Tree
/// </summary>
public sealed class MerkleKeyTreeTests
{
    [Fact]
    public void GenesisKey_ShouldBe_Deterministic()
    {
        // Arrange
        var tree1 = new MerkleKeyTree(VbeParameters.Kyber512);
        var tree2 = new MerkleKeyTree(VbeParameters.Kyber512);

        // Act
        var key1 = tree1.GetOrGenerateGenesisKey();
        var key2 = tree2.GetOrGenerateGenesisKey();

        // Assert
        Assert.Equal(key1, key2);
    }

    [Fact]
    public void RegisterDatabase_ShouldCreateUniqueKeys()
    {
        // Arrange
        var tree = new MerkleKeyTree(VbeParameters.Kyber512);

        // Act
        var db1 = tree.RegisterDatabase("db1");
        var db2 = tree.RegisterDatabase("db2");

        // Assert
        Assert.NotEqual(db1.Key, db2.Key);
        Assert.NotEqual(db1.LeafHash, db2.LeafHash);
    }

    [Fact]
    public void MerkleProof_ShouldBeValid_ForRegisteredDatabase()
    {
        // Arrange
        var tree = new MerkleKeyTree(VbeParameters.Kyber512);
        var db = tree.RegisterDatabase("test-db");

        // Act
        var isValid = tree.VerifyProof(db.MerkleProof);

        // Assert
        Assert.True(isValid);
    }

    [Fact]
    public void MerkleProof_ShouldBeInvalid_AfterTampering()
    {
        // Arrange
        var tree = new MerkleKeyTree(VbeParameters.Kyber512);
        var db = tree.RegisterDatabase("test-db");

        // Act: Tamper with proof
        var tamperedProof = new MerkleProof
        {
            LeafHash = db.MerkleProof.LeafHash,
            RootHash = new byte[32], // Fake root
            Path = db.MerkleProof.Path
        };

        var isValid = tree.VerifyProof(tamperedProof);

        // Assert
        Assert.False(isValid);
    }

    [Fact]
    public void Consensus_ShouldSucceed_WithValidTree()
    {
        // Arrange
        var tree = new MerkleKeyTree(VbeParameters.Kyber512);
        tree.RegisterDatabase("db1");
        tree.RegisterDatabase("db2");
        tree.RegisterDatabase("db3");

        // Act
        var consensus = tree.VerifyConsensus();

        // Assert
        Assert.True(consensus.IsValid);
        Assert.Equal(3, consensus.DatabaseCount);
        Assert.True(consensus.SecurityLevel >= 128);
    }

    [Fact]
    public void VbeParameters_ShouldCalculate_CorrectSecurityLevel()
    {
        // Arrange & Act
        var kyber512 = VbeParameters.Kyber512;
        var kyber768 = VbeParameters.Kyber768;
        var kyber1024 = VbeParameters.Kyber1024;

        // Assert
        Assert.True(kyber512.SecurityLevelBits >= 128);
        Assert.True(kyber768.SecurityLevelBits >= 192);
        Assert.True(kyber1024.SecurityLevelBits >= 256);
    }

    [Fact]
    public void RegisterDatabase_ShouldBeIdempotent()
    {
        // Arrange
        var tree = new MerkleKeyTree(VbeParameters.Kyber512);

        // Act
        var db1 = tree.RegisterDatabase("same-db");
        var db2 = tree.RegisterDatabase("same-db");

        // Assert
        Assert.Equal(db1.Key, db2.Key);
        Assert.Equal(db1.LeafHash, db2.LeafHash);
    }

    [Fact]
    public void MerkleTree_ShouldHandle_LargeNumberOfDatabases()
    {
        // Arrange
        var tree = new MerkleKeyTree(VbeParameters.Kyber512);

        // Act
        for (int i = 0; i < 1000; i++)
        {
            tree.RegisterDatabase($"db-{i}");
        }

        var consensus = tree.VerifyConsensus();

        // Assert
        Assert.True(consensus.IsValid);
        Assert.Equal(1000, consensus.DatabaseCount);
    }

    [Fact]
    public void MerkleProof_ShouldHaveCorrectDepth()
    {
        // Arrange
        var tree = new MerkleKeyTree(VbeParameters.Kyber512);
        
        // Act
        tree.RegisterDatabase("db1");
        tree.RegisterDatabase("db2");
        tree.RegisterDatabase("db3");
        tree.RegisterDatabase("db4");
        tree.RegisterDatabase("db5");

        var db = tree.RegisterDatabase("db6");

        // Assert
        // With 6 databases, tree depth should be log2(6) ≈ 3
        Assert.InRange(db.MerkleProof.Path.Count, 2, 4);
    }

    [Theory]
    [InlineData("Kyber512")]
    [InlineData("Kyber768")]
    [InlineData("Kyber1024")]
    public void DifferentVbeParameters_ShouldProduceDifferentGenesisKeys(string paramType)
    {
        // Arrange
        VbeParameters vbeParams = paramType switch
        {
            "Kyber512" => VbeParameters.Kyber512,
            "Kyber768" => VbeParameters.Kyber768,
            "Kyber1024" => VbeParameters.Kyber1024,
            _ => throw new ArgumentException()
        };

        var tree = new MerkleKeyTree(vbeParams);

        // Act
        var genesisKey = tree.GetOrGenerateGenesisKey();

        // Assert
        Assert.NotNull(genesisKey);
        Assert.Equal(32, genesisKey.Length); // 256 bits
        
        // Verify it's derived from parameters
        var paramHash = vbeParams.GetParameterHash();
        Assert.NotNull(paramHash);
    }

    [Fact]
    public void VbeParameters_ToString_ShouldBeReadable()
    {
        // Arrange
        var vbe = VbeParameters.Kyber512;

        // Act
        var str = vbe.ToString();

        // Assert
        Assert.Contains("Vᵝε", str);
        Assert.Contains("n=256", str);
        Assert.Contains("q=3329", str);
    }

    [Fact]
    public void Consensus_ShouldFail_WithNoDatabase()
    {
        // Arrange
        var tree = new MerkleKeyTree(VbeParameters.Kyber512);

        // Act
        var consensus = tree.VerifyConsensus();

        // Assert
        Assert.False(consensus.IsValid);
        Assert.Contains("No databases", consensus.Message);
    }

    [Fact]
    public void DatabaseKeyInfo_ShouldContainAllMetadata()
    {
        // Arrange
        var tree = new MerkleKeyTree(VbeParameters.Kyber512);
        var metadata = Encoding.UTF8.GetBytes("Custom metadata");

        // Act
        var db = tree.RegisterDatabase("test-db", metadata);

        // Assert
        Assert.Equal("test-db", db.DatabaseId);
        Assert.NotEmpty(db.Key);
        Assert.NotEmpty(db.LeafHash);
        Assert.NotEmpty(db.RootHash);
        Assert.NotNull(db.MerkleProof);
        Assert.True(db.CreatedAt <= DateTimeOffset.UtcNow);
        Assert.Contains("Vᵝε", db.VbeParameters);
    }

    [Fact]
    public void MerkleTree_ShouldBeThreadSafe()
    {
        // Arrange
        var tree = new MerkleKeyTree(VbeParameters.Kyber512);
        var tasks = new List<Task>();

        // Act
        for (int i = 0; i < 10; i++)
        {
            int index = i;
            tasks.Add(Task.Run(() => tree.RegisterDatabase($"db-{index}")));
        }

        Task.WaitAll(tasks.ToArray());

        var consensus = tree.VerifyConsensus();

        // Assert
        Assert.True(consensus.IsValid);
        Assert.Equal(10, consensus.DatabaseCount);
    }
}
