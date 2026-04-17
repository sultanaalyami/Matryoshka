using EntityCrypt.EFCore.Matryoshka;
using Xunit;

namespace EntityCrypt.EFCore.Tests;

/// <summary>
/// Tests for MatryoshkaSchemaEncryptor — deterministic table/column name encryption.
/// </summary>
public class SchemaEncryptorTests
{
    private const string MasterKey = "schema-test-key";

    [Fact]
    public void EncryptTableName_IsDeterministic()
    {
        var name1 = MatryoshkaSchemaEncryptor.EncryptTableName("Users", MasterKey);
        var name2 = MatryoshkaSchemaEncryptor.EncryptTableName("Users", MasterKey);

        Assert.Equal(name1, name2);
    }

    [Fact]
    public void EncryptTableName_HasCorrectPrefix()
    {
        var encrypted = MatryoshkaSchemaEncryptor.EncryptTableName("Products", MasterKey);

        Assert.StartsWith("mt_", encrypted);
    }

    [Fact]
    public void EncryptTableName_DifferentTables_DifferentNames()
    {
        var users = MatryoshkaSchemaEncryptor.EncryptTableName("Users", MasterKey);
        var orders = MatryoshkaSchemaEncryptor.EncryptTableName("Orders", MasterKey);

        Assert.NotEqual(users, orders);
    }

    [Fact]
    public void EncryptTableName_DifferentKeys_DifferentNames()
    {
        var name1 = MatryoshkaSchemaEncryptor.EncryptTableName("Users", "key-alpha");
        var name2 = MatryoshkaSchemaEncryptor.EncryptTableName("Users", "key-beta");

        Assert.NotEqual(name1, name2);
    }

    [Fact]
    public void EncryptColumnName_IsDeterministic()
    {
        var col1 = MatryoshkaSchemaEncryptor.EncryptColumnName("Email", "Users", MasterKey);
        var col2 = MatryoshkaSchemaEncryptor.EncryptColumnName("Email", "Users", MasterKey);

        Assert.Equal(col1, col2);
    }

    [Fact]
    public void EncryptColumnName_HasCorrectPrefix()
    {
        var encrypted = MatryoshkaSchemaEncryptor.EncryptColumnName("Name", "Users", MasterKey);

        Assert.StartsWith("mc_", encrypted);
    }

    [Fact]
    public void EncryptColumnName_SameColumnDifferentTables_DifferentNames()
    {
        var usersEmail = MatryoshkaSchemaEncryptor.EncryptColumnName("Email", "Users", MasterKey);
        var ordersEmail = MatryoshkaSchemaEncryptor.EncryptColumnName("Email", "Orders", MasterKey);

        // Same column name in different tables → different encrypted names
        Assert.NotEqual(usersEmail, ordersEmail);
    }

    [Fact]
    public void EncryptedNames_AreValidDbIdentifiers()
    {
        var tableName = MatryoshkaSchemaEncryptor.EncryptTableName("LongTableNameThatExceedsNormal", MasterKey);
        var colName = MatryoshkaSchemaEncryptor.EncryptColumnName("VeryLongColumnName", "Table", MasterKey);

        // Should be short enough for DB identifiers (mt_ + 12 hex = 15 chars)
        Assert.True(tableName.Length <= 20);
        Assert.True(colName.Length <= 20);

        // Should contain only valid identifier characters
        Assert.Matches(@"^mt_[a-f0-9]+$", tableName);
        Assert.Matches(@"^mc_[a-f0-9]+$", colName);
    }

    [Fact]
    public void EncryptTableName_AlreadyEncrypted_DoubleEncryptionProducesDifferentResult()
    {
        // Prove that double-encryption WOULD produce a different name
        // (this is the bug the idempotency guard prevents)
        var first = MatryoshkaSchemaEncryptor.EncryptTableName("Users", MasterKey);
        var second = MatryoshkaSchemaEncryptor.EncryptTableName(first, MasterKey);

        // Without the guard, the convention would produce 'second' instead of 'first'
        Assert.NotEqual(first, second);
        // Both start with mt_ — the guard detects this prefix
        Assert.StartsWith("mt_", first);
        Assert.StartsWith("mt_", second);
    }

    [Fact]
    public void EncryptColumnName_AlreadyEncrypted_DoubleEncryptionProducesDifferentResult()
    {
        var first = MatryoshkaSchemaEncryptor.EncryptColumnName("Email", "Users", MasterKey);
        var second = MatryoshkaSchemaEncryptor.EncryptColumnName(first, "Users", MasterKey);

        Assert.NotEqual(first, second);
        Assert.StartsWith("mc_", first);
        Assert.StartsWith("mc_", second);
    }
}
