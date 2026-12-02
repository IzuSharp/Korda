using System.Collections.Immutable;

namespace Korda.Orm;

public partial class WithClause
{
    /// <summary>Selects named result columns from a qualified table name.</summary>
    public Query<T> SelectFrom<T>(SqlName name, Projection<T> output)
    {
        if (name is { Segments: [var local] } && declarations.FirstOrDefault(cte => cte.Node.Name == local) is { } definition)
        {
            // Preserve the CTE identity so the result reader can trace its actual projected expressions.
            var source = new CteReference<T>(new(definition.Node.Id, RelationId.Allocate(), local),
                definition.Node.Columns, definition.Captured);
            return Bind(Sql.Select(SqlSemanticBuilder.RebindProjection(output, source.Id).WithDeclaredParts([])).From(source));
        }
        return Bind(Sql.SelectFrom(name, output));
    }

    /// <summary>Selects from a declared SQL relation, binding the output to the new relation's lexical identity.</summary>
    public Query<T> SelectFrom<T>(SqlFragment fragment, string alias, Projection<T> output)
        => Bind(Sql.SelectFrom(fragment, alias, output));

    /// <summary>Selects from a profile-specific table expression containing typed SQL parts.</summary>
    public Query<T> SelectFrom<T>(SqlProfile profile, string expression, string alias, Projection<T> output,
        params SqlTemplatePart[] parts) => SelectFrom(Sql.Fragment(profile, expression, parts), alias, output);

    /// <summary>Selects from a table expression with positional typed field bindings.</summary>
    public Query<T> SelectFrom<T>(SqlProfile profile, string expression, string alias, Projection<T> output,
        IField firstBinding, params IField[] remainingBindings) =>
        SelectFrom(Sql.Fragment(profile, expression, DeclaredSql.FieldParts(firstBinding, remainingBindings)), alias, output);


}

internal static partial class SqlSemanticBuilder
{
    internal static Projection<T> RebindProjection<T>(Projection<T> declaration, RelationId relation)
    {
        ArgumentNullException.ThrowIfNull(declaration);
        RequireFlat(declaration.Shape, declaration.Fields.Length);
        var rebound = ImmutableArray.CreateBuilder<IField>(declaration.Fields.Length);
        foreach (var column in declaration.Shape.Columns)
            rebound.Add(QueryProjection.Payload(declaration.Fields[column.Ordinal]).RebindProjectedColumn(relation, column));
        return new(declaration.Shape, rebound.MoveToImmutable());
    }
}
