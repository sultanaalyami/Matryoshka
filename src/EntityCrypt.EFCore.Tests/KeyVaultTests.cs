using EntityCrypt.EFCore.Matryoshka;
using Xunit;

namespace EntityCrypt.EFCore.Tests;

/// <summary>
/// Tests for MatryoshkaKeyVault — key-derived database naming and fingerprinting.
/// </summary>
public class KeyVaultTests
{
    [Fact]
    public void DeriveDbName_IsDeterministic()
    {
        var name1 = MatryoshkaKeyVault.DeriveDbName("my-key");
        var name2 = MatryoshkaKeyVault.DeriveDbName("my-key");

        Assert.Equal(name1, name2);
    }

    [Fact]
    public void DeriveDbName_HasCorrectPrefix()
    {
        var name = MatryoshkaKeyVault.DeriveDbName("test-key");

        Assert.StartsWith("matryoshka_", name);
    }

    [Fact]
    public void DeriveDbName_HasCorrectLength()
    {
        var name = MatryoshkaKeyVault.DeriveDbName("any-key");

        // matryoshka_ (11) + 8 hex chars = 19
        Assert.Equal(19, name.Length);
    }

    [Fact]
    public void DeriveDbName_DifferentKeys_DifferentNames()
    {
        var name1 = MatryoshkaKeyVault.DeriveDbName("key-alpha");
        var name2 = MatryoshkaKeyVault.DeriveDbName("key-beta");

        Assert.NotEqual(name1, name2);
    }

    [Fact]
    public void DeriveDbSuffix_Is8HexChars()
    {
        var suffix = MatryoshkaKeyVault.DeriveDbSuffix("test");

        Assert.Equal(8, suffix.Length);
        Assert.Matches(@"^[a-f0-9]{8}$", suffix);
    }

    [Fact]
    public void DeriveKeyFingerprint_IsDeterministic()
    {
        var fp1 = MatryoshkaKeyVault.DeriveKeyFingerprint("my-key");
        var fp2 = MatryoshkaKeyVault.DeriveKeyFingerprint("my-key");

        Assert.Equal(fp1, fp2);
    }

    [Fact]
    public void DeriveKeyFingerprint_Is64HexChars()
    {
        var fp = MatryoshkaKeyVault.DeriveKeyFingerprint("test");

        // SHA256 = 256 bits = 64 hex chars
        Assert.Equal(64, fp.Length);
        Assert.Matches(@"^[a-f0-9]{64}$", fp);
    }

    [Fact]
    public void DeriveKeyFingerprint_DifferentFromDbSuffix()
    {
        // Fingerprint and DB suffix use different HMAC contexts
        // so they should never be derivable from each other
        var suffix = MatryoshkaKeyVault.DeriveDbSuffix("my-key");
        var fingerprint = MatryoshkaKeyVault.DeriveKeyFingerprint("my-key");

        Assert.DoesNotContain(suffix, fingerprint);
    }

    [Fact]
    public void DeriveKeyFingerprint_DifferentKeys_DifferentFingerprints()
    {
        var fp1 = MatryoshkaKeyVault.DeriveKeyFingerprint("key-1");
        var fp2 = MatryoshkaKeyVault.DeriveKeyFingerprint("key-2");

        Assert.NotEqual(fp1, fp2);
    }

    [Fact]
    public void ApplyDerivedDbName_SqlServer_ReplacesInitialCatalog()
    {
        var original = "Server=localhost;Initial Catalog=mydb;Trusted_Connection=true;";
        var modified = MatryoshkaKeyVault.ApplyDerivedDbName(original, "test-key");
        var expected = MatryoshkaKeyVault.DeriveDbName("test-key");

        Assert.Contains(expected, modified);
        Assert.DoesNotContain("mydb", modified);
    }

    [Fact]
    public void ApplyDerivedDbName_Generic_ReplacesDatabase()
    {
        var original = "Server=localhost;Database=mydb;";
        var modified = MatryoshkaKeyVault.ApplyDerivedDbName(original, "test-key");
        var expected = MatryoshkaKeyVault.DeriveDbName("test-key");

        Assert.Contains(expected, modified);
    }
}
