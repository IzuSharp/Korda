namespace Korda.Orm;

// Follow projected values through query boundaries by relation identity and column ordinal.
internal sealed class ProjectionOrigins
{
    private readonly Dictionary<RelationId, (QueryNode Query, ResultShape? Shape)> sources = [];
    private readonly Dictionary<RelationId, RelationDecorationNode> decorations = [];
    private readonly Dictionary<RelationId, TableFunctionNode> functions = [];
    private readonly Dictionary<CteId, CteDefinitionNode> definitions = [];
    private readonly Dictionary<RelationId, CteReferenceNode> references = [];

    internal void Observe(SqlNode node)
    {
        switch (node)
        {
            case DerivedTableNode table: sources[table.Relation] = (table.Query, table.Columns); break;
            case TableFunctionNode function: functions[function.Relation] = function; break;
            case RelationDecorationNode decoration: decorations[decoration.Relation] = decoration; break;
            case CteDefinitionNode definition: definitions[definition.Id] = definition; break;
            case CteReferenceNode reference: references[reference.Relation] = reference; break;
        }
    }

    internal static bool Output(QueryNode query, int ordinal, Func<SqlNode, bool> carries) => query switch
    {
        SetNode set => Output(set.Left, ordinal, carries) || Output(set.Right, ordinal, carries),
        SelectNode select when ordinal < select.Projection.Length => carries(select.Projection[ordinal].Expression),
        _ => false
    };

    internal bool Column(RelationId relation, string name, HashSet<SqlNode> visited, Func<SqlNode, bool> carries,
        Func<TableFunctionNode, int, bool>? functionOutput = null)
    {
        if (functionOutput is not null && functions.TryGetValue(relation, out var function)) return From(function);
        if (!sources.TryGetValue(relation, out var source))
        {
            if (decorations.TryGetValue(relation, out var decorated) && visited.Add(decorated))
                return From(decorated.Source);
            if (!references.TryGetValue(relation, out var reference) ||
                !definitions.TryGetValue(reference.Cte, out var definition) || definition.Body is not QueryNode body)
                return false;
            source = (body, reference.Columns ?? definition.Columns);
        }

        QueryNode left = source.Query;
        while (left is SetNode set) left = set.Left;
        if (left is TableProjectionNode projection) return From(projection.Source);
        if (left is not SelectNode select) return false;
        for (int i = 0; i < select.Projection.Length; ++i)
            if ((source.Shape?.Columns[i].Alias ?? select.Projection[i].Alias) == name)
                return Output(source.Query, i, carries);
        return false;

        bool From(SqlNode table) => table switch
        {
            DerivedTableNode derived => Column(derived.Relation, name, visited, carries, functionOutput),
            CteReferenceNode cte => Column(cte.Relation, name, visited, carries, functionOutput),
            TableFunctionNode tableFunction when functionOutput is not null => tableFunction.Columns.Any(column => column.Alias == name && functionOutput(tableFunction, column.Ordinal)),
            RelationDecorationNode wrapper => From(wrapper.Source),
            JoinedRelationNode join => From(join.Left) || From(join.Join.Right),
            _ => false
        };
    }
}
