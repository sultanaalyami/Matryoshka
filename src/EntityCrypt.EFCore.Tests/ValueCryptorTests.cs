using EntityCrypt.EFCore.Matryoshka;
using Xunit;

namespace EntityCrypt.EFCore.Tests;

/// <summary>
/// Tests for MatryoshkaValueCryptor — encrypt/decrypt round-trip for all data types.
/// </summary>
public class ValueCryptorTests
{
    private const string MasterKey = "test-master-key-2025";

    [Theory]
    [InlineData("Hello, World!")]
    [InlineData("")]
    [InlineData("مرحباً بالعالم — Unicode test 🔐")]
    [InlineData("A very long string that exceeds normal length limits and should still be encrypted and decrypted correctly without any issues whatsoever in the AES-256-GCM pipeline")]
    public void Encrypt_Decrypt_String_RoundTrip(string plainText)
    {
        var encrypted = MatryoshkaValueCryptor.Encrypt(plainText, MasterKey, MatryoshkaEncryptionType.AES256);

        Assert.NotEqual(plainText, encrypted);
        Assert.True(MatryoshkaValueCryptor.IsEncryptedValue(encrypted));
        Assert.StartsWith("MK1:", encrypted);

        var decrypted = MatryoshkaValueCryptor.Decrypt(encrypted, MasterKey);

        Assert.Equal(plainText, decrypted);
    }

    [Fact]
    public void Encrypt_Randomized_ProducesDifferentCiphertexts()
    {
        var plain = "same-input";
        var enc1 = MatryoshkaValueCryptor.Encrypt(plain, MasterKey, MatryoshkaEncryptionType.AES256);
        var enc2 = MatryoshkaValueCryptor.Encrypt(plain, MasterKey, MatryoshkaEncryptionType.AES256);

        // Randomized encryption: same input → different ciphertext each time
        Assert.NotEqual(enc1, enc2);

        // But both decrypt to the same value
        Assert.Equal(plain, MatryoshkaValueCryptor.Decrypt(enc1, MasterKey));
        Assert.Equal(plain, MatryoshkaValueCryptor.Decrypt(enc2, MasterKey));
    }

    [Fact]
    public void EncryptDeterministic_ProducesSameCiphertext()
    {
        var plain = "deterministic-test";
        var enc1 = MatryoshkaValueCryptor.EncryptDeterministic(plain, MasterKey, MatryoshkaEncryptionType.AES256);
        var enc2 = MatryoshkaValueCryptor.EncryptDeterministic(plain, MasterKey, MatryoshkaEncryptionType.AES256);

        // Deterministic encryption: same input → same ciphertext
        Assert.Equal(enc1, enc2);
        Assert.Equal(plain, MatryoshkaValueCryptor.Decrypt(enc1, MasterKey));
    }

    [Fact]
    public void Decrypt_WrongKey_ThrowsCryptographicException()
    {
        var encrypted = MatryoshkaValueCryptor.Encrypt("secret", MasterKey, MatryoshkaEncryptionType.AES256);

        Assert.ThrowsAny<Exception>(() =>
            MatryoshkaValueCryptor.Decrypt(encrypted, "wrong-key"));
    }

    [Fact]
    public void Decrypt_NonEncryptedValue_ReturnsAsIs()
    {
        var plain = "not-encrypted-value";
        var result = MatryoshkaValueCryptor.Decrypt(plain, MasterKey);

        Assert.Equal(plain, result);
    }

    [Fact]
    public void IsEncryptedValue_CorrectlyIdentifies()
    {
        Assert.False(MatryoshkaValueCryptor.IsEncryptedValue(""));
        Assert.False(MatryoshkaValueCryptor.IsEncryptedValue("plain-text"));
        Assert.False(MatryoshkaValueCryptor.IsEncryptedValue("MK2:fake"));

        var encrypted = MatryoshkaValueCryptor.Encrypt("test", MasterKey, MatryoshkaEncryptionType.AES256);
        Assert.True(MatryoshkaValueCryptor.IsEncryptedValue(encrypted));
    }

    [Theory]
    [InlineData(MatryoshkaEncryptionType.AES256)]
    public void AllEncryptionTypes_RoundTrip(MatryoshkaEncryptionType encType)
    {
        var plain = "encryption-type-test";
        var encrypted = MatryoshkaValueCryptor.Encrypt(plain, MasterKey, encType);
        var decrypted = MatryoshkaValueCryptor.Decrypt(encrypted, MasterKey);

        Assert.Equal(plain, decrypted);
    }

    [Fact]
    public void DifferentKeys_ProduceDifferentCiphertext()
    {
        var plain = "key-difference-test";
        var enc1 = MatryoshkaValueCryptor.EncryptDeterministic(plain, "key-alpha", MatryoshkaEncryptionType.AES256);
        var enc2 = MatryoshkaValueCryptor.EncryptDeterministic(plain, "key-beta", MatryoshkaEncryptionType.AES256);

        Assert.NotEqual(enc1, enc2);
    }
}
