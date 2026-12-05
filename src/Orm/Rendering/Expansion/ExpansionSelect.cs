using System.Collections.Immutable;

namespace Korda.Orm;

internal static class ExpansionSelect
{
    internal static readonly DistinctSpecNode All = new(SelectDistinctKind.All, []);
    internal static readonly SqlTypeDescriptor Int = SqlTypes.Int32.Descriptor;
    internal static readonly SqlTypeDescriptor Long = SqlTypes.Int64.Descriptor;
    internal static readonly SqlTypeDescriptor Bool = SqlTypes.NullableBoolean.Descriptor;

    internal static LiteralNode Number(int value) => new(new TypedLiteral.IntegerValue(value), Int);
    internal static SelectNode From(SqlNode? relation, ImmutableArray<ProjectionItem> items, SqlNode? where = null) =>
        new(items, relation, [], where, [], null, [], null, [], null, null, All, [], null);

    internal static DerivedTableNode Derived(QueryNode query, string alias) => new(query, RelationId.Allocate(), alias);
    internal static ColumnNode Column(RelationId relation, ProjectionItem item) =>
        new(relation, new SqlName([item.Alias]), item.Type, SqlSemanticBuilder.EffectiveConversion(item.Expression));

    internal static KordaOrmException Unsupported(SqlProfile profile, string reason, string? path = null, string? operation = null) =>
        new("KORM-DIALECT-001", operation ?? reason, $"Feature '{reason}' is not supported by profile '{profile.Family}'.")
            { Profile = profile, ExpressionPath = path };

    internal static RelationId Relation(SqlNode node) => node switch
    {
        TableNode t => t.Relation, DerivedTableNode t => t.Relation, CteReferenceNode t => t.Relation,
        SqlFragmentTableNode t => t.Relation, TableFunctionNode t => t.Relation, RelationDecorationNode t => t.Relation,
        JsonTableNode t => t.Relation, XmlTableNode t => t.Relation,
        _ => throw new KordaOrmException("KORM-MODEL-001", "Relation", "Expected a relation declaration.")
    };

    internal static ImmutableHashSet<RelationId> Locals(SelectNode query)
    {
        var ids = ImmutableHashSet.CreateBuilder<RelationId>();
        if (query.From is not null) ids.UnionWith(SqlSemanticBuilder.SourceRelations(query.From));
        foreach (var join in query.Joins)
            ids.UnionWith(SqlSemanticBuilder.SourceRelations(join.Right));
        return ids.ToImmutable();
    }


}

// Reserve visible and nested aliases before introducing a new derived-table scope.
// Use case-insensitive collision avoidance for generated names across the four profiles.
internal sealed class ExpansionNames : ExpansionTree
{
    private readonly HashSet<string> used = new(StringComparer.OrdinalIgnoreCase);

    internal ExpansionNames(SqlNode root) => Visit(root);
    internal string Take(string stem)
    {
        string candidate = stem;
        int suffix = 0;
        while (!used.Add(candidate))
            candidate = stem + (++suffix).ToString(System.Globalization.CultureInfo.InvariantCulture);
        return candidate;
    }

    internal string TakePrefix(string stem, params string[] suffixes)
    {
        int number = 0;
        while (true)
        {
            string prefix = number == 0 ? stem : stem + number.ToString(System.Globalization.CultureInfo.InvariantCulture) + "_";
            if (suffixes.All(suffix => !used.Contains(prefix + suffix)))
            {
                foreach (string suffix in suffixes) used.Add(prefix + suffix);
                return prefix;
            }
            number++;
        }
    }

    protected override SqlNode RewriteNode(SqlNode node)
    {
        switch (node)
        {
            case SelectNode select:
                foreach (var item in select.Projection) used.Add(item.Alias);
                break;
            case ColumnNode col:
                foreach (var segment in col.Name.Segments) used.Add(segment);
                break;
            case DataChangeDeltaNode t:
                used.Add(t.Alias);
                foreach (var column in t.Shape.Columns) used.Add(column.Alias);
                break;
            case TableNode t: used.Add(t.Alias ?? t.Name.Segments[^1]); break;
            case DerivedTableNode t: used.Add(t.Alias); break;
            case CteDefinitionNode t: used.Add(t.Name); break;
            case CteReferenceNode t: used.Add(t.Alias); break;
            case SqlFragmentTableNode t: used.Add(t.Alias); break;
            case TableFunctionNode t: used.Add(t.Alias); break;
            case RelationDecorationNode t: used.Add(t.Alias); break;
            case JsonTableNode t: used.Add(t.Alias); break;
            case XmlTableNode t: used.Add(t.Alias); break;
            case NamedWindowNode w: used.Add(w.Name); break;
        }
        return Children(node);
    }
}
