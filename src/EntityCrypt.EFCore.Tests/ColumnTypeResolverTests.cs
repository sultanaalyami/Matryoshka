using EntityCrypt.EFCore.Matryoshka;
using Xunit;

namespace EntityCrypt.EFCore.Tests;

/// <summary>
/// Tests for MatryoshkaColumnTypeResolver — provider-agnostic column type detection.
/// </summary>
public class ColumnTypeResolverTests
{
    [Theory]
    [InlineData("SqlServerOptionsExtension", "SqlServer", "nvarchar(450)", "nvarchar(max)")]
    [InlineData("SqliteOptionsExtension", "SQLite", "TEXT", "TEXT")]
    [InlineData("NpgsqlOptionsExtension", "PostgreSQL", "varchar(450)", "text")]
    [InlineData("MySqlOptionsExtension", "MySQL", "varchar(450)", "longtext")]
    [InlineData("PomeloMySqlOptionsExtension", "MySQL", "varchar(450)", "longtext")]
    [InlineData("OracleOptionsExtension", "Oracle", "varchar2(450)", "clob")]
    public void FromProvider_DetectsCorrectTypes(string extensionName, string expectedProvider,
        string expectedIndexed, string expectedMax)
    {
        var resolver = MatryoshkaColumnTypeResolver.FromProvider(extensionName);

        Assert.Equal(expectedProvider, resolver.ProviderName);
        Assert.Equal(expectedIndexed, resolver.IndexedColumnType);
        Assert.Equal(expectedMax, resolver.MaxColumnType);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("UnknownOptionsExtension")]
    public void FromProvider_UnknownProvider_UsesGenericDefaults(string? providerName)
    {
        var resolver = MatryoshkaColumnTypeResolver.FromProvider(providerName);

        Assert.Equal("Generic", resolver.ProviderName);
        Assert.Equal("varchar(450)", resolver.IndexedColumnType);
        Assert.Equal("text", resolver.MaxColumnType);
    }

    [Fact]
    public void FromProvider_CaseInsensitive()
    {
        var upper = MatryoshkaColumnTypeResolver.FromProvider("SQLSERVEROPTIONSEXTENSION");
        var lower = MatryoshkaColumnTypeResolver.FromProvider("sqlserveroptionsextension");

        Assert.Equal(upper.ProviderName, lower.ProviderName);
        Assert.Equal(upper.IndexedColumnType, lower.IndexedColumnType);
    }
}
