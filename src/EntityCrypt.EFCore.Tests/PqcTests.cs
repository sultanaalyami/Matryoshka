#pragma warning disable SYSLIB5006

using EntityCrypt.EFCore.Matryoshka;
using Xunit;

namespace EntityCrypt.EFCore.Tests;

/// <summary>
/// Tests for MatryoshkaPqc — ML-KEM post-quantum key generation and session management.
/// </summary>
public class PqcTests
{
    [Fact]
    public void GenerateKeys_ProducesValidKeyPair()
    {
        var keys = MatryoshkaPqc.GenerateKeys();

        Assert.NotNull(keys.PublicKey);
        Assert.NotNull(keys.PrivateKey);
        Assert.NotEmpty(keys.PublicKey);
        Assert.NotEmpty(keys.PrivateKey);
    }

    [Fact]
    public void CreateSession_ProducesValidSession()
    {
        var keys = MatryoshkaPqc.GenerateKeys();
        var session = MatryoshkaPqc.CreateSession(keys.PublicKey);

        Assert.NotNull(session.KemCiphertext);
        Assert.NotNull(session.SharedSecret);
        Assert.NotEmpty(session.KemCiphertext);
        Assert.NotEmpty(session.SharedSecret);
    }

    [Fact]
    public void RecoverSharedSecret_MatchesOriginal()
    {
        var keys = MatryoshkaPqc.GenerateKeys();
        var session = MatryoshkaPqc.CreateSession(keys.PublicKey);
        var recovered = MatryoshkaPqc.RecoverSharedSecret(keys.PrivateKey, session.KemCiphertext);

        Assert.Equal(session.SharedSecret, recovered);
    }

    [Fact]
    public void DeriveHybridKey_ProducesConsistentKey()
    {
        var keys = MatryoshkaPqc.GenerateKeys();
        var session = MatryoshkaPqc.CreateSession(keys.PublicKey);

        var key1 = MatryoshkaPqc.DeriveHybridKey("master", session.SharedSecret);
        var key2 = MatryoshkaPqc.DeriveHybridKey("master", session.SharedSecret);

        Assert.Equal(key1, key2);
        Assert.Equal(32, key1.Length); // 256-bit key
    }

    [Fact]
    public void DeriveHybridKey_DifferentMasterKeys_DifferentResults()
    {
        var sharedSecret = new byte[32];
        Random.Shared.NextBytes(sharedSecret);

        var key1 = MatryoshkaPqc.DeriveHybridKey("key-1", sharedSecret);
        var key2 = MatryoshkaPqc.DeriveHybridKey("key-2", sharedSecret);

        Assert.NotEqual(key1, key2);
    }

    [Fact]
    public void DerivePqcOnlyKey_Produces256BitKey()
    {
        var sharedSecret = new byte[32];
        Random.Shared.NextBytes(sharedSecret);

        var key = MatryoshkaPqc.DerivePqcOnlyKey(sharedSecret);

        Assert.Equal(32, key.Length);
    }

    [Fact]
    public void HybridEncryption_RoundTrip_WithPqc()
    {
        var keys = MatryoshkaPqc.GenerateKeys();
        var session = MatryoshkaPqc.CreateSession(keys.PublicKey);
        var recovered = MatryoshkaPqc.RecoverSharedSecret(keys.PrivateKey, session.KemCiphertext);

        var plain = "post-quantum-secret";
        var encrypted = MatryoshkaValueCryptor.Encrypt(plain, "master-key", MatryoshkaEncryptionType.Hybrid, recovered);
        var decrypted = MatryoshkaValueCryptor.Decrypt(encrypted, "master-key", recovered);

        Assert.Equal(plain, decrypted);
        Assert.NotEqual(plain, encrypted);
    }

    [Fact]
    public void GenerateKeys_EachCallProducesDifferentKeys()
    {
        var keys1 = MatryoshkaPqc.GenerateKeys();
        var keys2 = MatryoshkaPqc.GenerateKeys();

        Assert.NotEqual(keys1.PublicKey, keys2.PublicKey);
        Assert.NotEqual(keys1.PrivateKey, keys2.PrivateKey);
    }
}

#pragma warning restore SYSLIB5006
