using Microsoft.EntityFrameworkCore.Metadata.Conventions;
using Microsoft.EntityFrameworkCore.Metadata.Conventions.Infrastructure;

namespace EntityCrypt.EFCore.Matryoshka;

/// <summary>
/// Plugin يسجّل Convention تشفير المخطط مع EF Core.
/// المزود مكتشف مسبقاً في UseMatryoshka ومخزّن في Options.
/// </summary>
internal sealed class MatryoshkaConventionSetPlugin : IConventionSetPlugin
{
    private readonly MatryoshkaOptions _options;

    public MatryoshkaConventionSetPlugin(MatryoshkaOptions options)
    {
        _options = options;
    }

    public ConventionSet ModifyConventions(ConventionSet conventionSet)
    {
        conventionSet.ModelFinalizingConventions.Add(
            new MatryoshkaSchemaConvention(_options, _options.ColumnTypeResolver));
        return conventionSet;
    }
}
