using System.Collections.Immutable;
using D = Korda.Orm.Ddl;

namespace Korda.Orm;

public sealed partial class SqlFragment
{
    /// <summary>Declares a result query with the ordered scalar columns and conversions of the supplied projection.</summary>
    public Query<TRow> AsQuery<TRow>(Projection<TRow> projection)
    {
        if (projection is null || projection.Fields.IsEmpty || !node.HasResultQueryRole)
            throw SqlFragmentLexer.InvalidQuery();
        var output = RelationId.Allocate();
        var result = SqlSemanticBuilder.RebindProjection(projection, output);
        return new(result, SqlSemanticBuilder.FragmentQuery(node, output, result.Shape), captured);
    }
}

public static partial class Sql
{
    /// <summary>Declares the output layout of trusted result-query text with explicit typed children.</summary>
    public static Query<T> ResultQuery<T>(SqlProfile profile, string text, Projection<T> projection, params SqlTemplatePart[] parts) =>
        MakeFragment(profile, text, parts, requireQuery: true).AsQuery(projection);

    /// <summary>Gives a complete SQL query fragment a statically declared scalar output layout.</summary>
    public static Query<T> ResultQuery<T>(SqlFragment fragment, Projection<T> projection)
    {
        ArgumentNullException.ThrowIfNull(fragment);
        return fragment.AsQuery(projection);
    }
}

internal static partial class SqlSemanticBuilder
{
    internal static SqlFragmentQueryNode FragmentQuery(SqlFragmentNode node, RelationId output, ResultShape shape)
    {
        if (!node.HasResultQueryRole || shape.Columns.IsEmpty || shape.Members.Any(m => m.Kind != ResultMemberKind.Scalar))
            throw SqlFragmentLexer.InvalidQuery();
        return new(node, output, shape);
    }

    internal static ImmutableArray<ProjectionItem> QueryOutputs(QueryNode query)
    {
        while (query is SetNode set) query = set.Left;
        return query switch
        {
            SelectNode select => select.Projection,
            SqlFragmentQueryNode declared => [.. declared.Shape.Columns.Select(c =>
                new ProjectionItem(Column(declared.OutputRelation, new SqlName([c.Alias]), c.Type, c.ConversionId), c.Alias, c.Type))],
            _ => throw new KordaOrmException("KORM-MODEL-001", "QueryOutputs", "Unknown query result declaration.")
        };
    }
}

public static partial class DdlOperations
{
    /// <summary>Sets a declared SQL result query as the view body.</summary>
    public static DdlBuilder<D.Create, D.View> As<T>(this DdlBuilder<D.Create, D.View> view,
        SqlFragment fragment, Projection<T> projection) => view.As(Sql.ResultQuery(fragment, projection));

    /// <summary>Declares a complete, profile-specific view query with a static projection and typed holes.</summary>
    public static DdlBuilder<D.Create, D.View> As<T>(this DdlBuilder<D.Create, D.View> view,
        SqlProfile profile, string text, Projection<T> projection, params SqlTemplatePart[] parts) =>
        view.As(Sql.ResultQuery(profile, text, projection, parts));

    /// <summary>Sets a declared SQL result query as the view body.</summary>
    public static DdlBuilder<D.Create, D.MaterializedView> As<T>(this DdlBuilder<D.Create, D.MaterializedView> view,
        SqlFragment fragment, Projection<T> projection) => view.As(Sql.ResultQuery(fragment, projection));

    /// <summary>Declares a complete, profile-specific view query with a static projection and typed holes.</summary>
    public static DdlBuilder<D.Create, D.MaterializedView> As<T>(this DdlBuilder<D.Create, D.MaterializedView> view,
        SqlProfile profile, string text, Projection<T> projection, params SqlTemplatePart[] parts) =>
        view.As(Sql.ResultQuery(profile, text, projection, parts));

}
