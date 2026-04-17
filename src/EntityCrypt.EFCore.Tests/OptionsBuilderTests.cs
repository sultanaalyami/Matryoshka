using EntityCrypt.EFCore.Matryoshka;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace EntityCrypt.EFCore.Tests;

/// <summary>
/// Tests for MatryoshkaOptionsBuilder — fluent API configuration.
/// Uses UseMatryoshka to exercise the builder indirectly.
/// </summary>
public class OptionsBuilderTests
{
    [Fact]
    public void UseMatryoshka_NullKey_Throws()
    {
        using var conn = new SqliteConnection("DataSource=:memory:");
        conn.Open();

        Assert.Throws<ArgumentException>(() =>
            new DbContextOptionsBuilder()
                .UseSqlite(conn)
                .UseMatryoshka(null!));
    }

    [Fact]
    public void UseMatryoshka_EmptyKey_Throws()
    {
        using var conn = new SqliteConnection("DataSource=:memory:");
        conn.Open();

        Assert.Throws<ArgumentException>(() =>
            new DbContextOptionsBuilder()
                .UseSqlite(conn)
                .UseMatryoshka(""));
    }

    [Fact]
    public void UseMatryoshka_WhitespaceKey_Throws()
    {
        using var conn = new SqliteConnection("DataSource=:memory:");
        conn.Open();

        Assert.Throws<ArgumentException>(() =>
            new DbContextOptionsBuilder()
                .UseSqlite(conn)
                .UseMatryoshka("   "));
    }

    [Fact]
    public void UseMatryoshka_ValidKey_ReturnsBuilder()
    {
        using var conn = new SqliteConnection("DataSource=:memory:");
        conn.Open();

        var builder = new DbContextOptionsBuilder()
            .UseSqlite(conn);

        var result = builder.UseMatryoshka("valid-key", m => m.ShowMigrationWarnings(false));

        Assert.NotNull(result);
        Assert.Same(builder, result);
    }

    [Fact]
    public void UseMatryoshka_WithAdvancedOptions_DoesNotThrow()
    {
        using var conn = new SqliteConnection("DataSource=:memory:");
        conn.Open();

        var builder = new DbContextOptionsBuilder()
            .UseSqlite(conn)
            .UseMatryoshka("key", m => m
                .WithEncryptionType(MatryoshkaEncryptionType.AES256)
                .EncryptTableNames(true)
                .EncryptColumnNames(true)
                .EncryptValues(true)
                .PreserveRelationships(true)
                .EncryptPrimaryKeys(false)
                .ShowMigrationWarnings(false)
                .Exclude<TestEntity>()
                .ExcludeProperty<TestEntity>("Name"));

        Assert.NotNull(builder);
    }

    [Fact]
    public void UseMatryoshka_PostQuantum_WithoutPqcKeys_Throws()
    {
        using var conn = new SqliteConnection("DataSource=:memory:");
        conn.Open();

        Assert.Throws<InvalidOperationException>(() =>
            new DbContextOptionsBuilder()
                .UseSqlite(conn)
                .UseMatryoshka("key", m => m
                    .WithEncryptionType(MatryoshkaEncryptionType.PostQuantum)
                    .ShowMigrationWarnings(false)));
    }

    public class TestEntity
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
    }
}
