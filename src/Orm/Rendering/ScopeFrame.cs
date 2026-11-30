namespace Korda.Orm;

// Independent C# lexical binding for the scope entry/exit semantics of jOOQ AbstractContext
// and DefaultRenderContext.scopeEnd0, 3.21.10 (3c58109e7ab69772de75e640852935ee7e284177).
internal sealed class ScopeFrame(ScopeFrame? parent)
{
    private readonly Dictionary<RelationId, SqlName> relations = [];
    private readonly Dictionary<CteId, string> ctes = [];

    internal static ScopeFrame? Enter(SqlNode node, ScopeFrame? parent)
    {
        if (node is not (SelectNode or SetNode or DmlNode)) return parent;
        var frame = new ScopeFrame(parent);
        switch (node)
        {
            case SelectNode select:
                frame.Definitions(select.Ctes);
                if (select.From is not null) frame.Bind(select.From);
                foreach (var join in select.Joins) frame.Bind(join.Right);
                break;
            case SetNode set:
                frame.Definitions(set.Ctes);
                break;
            case DmlNode mutation:
                frame.Bind(mutation is KeyedMergeNode keyed ? keyed.Target : DmlValidator.Target(mutation));
                frame.Definitions(DmlValidator.Ctes(mutation));
                if (mutation is UpdateNode update) foreach (var table in update.From) frame.Bind(table);
                if (mutation is DeleteNode delete) foreach (var table in delete.Using) frame.Bind(table);
                if (mutation is MergeNode merge) frame.Bind(merge.Source);
                break;
        }
        return frame;
    }

    private void Definitions(IEnumerable<CteDefinitionNode> definitions)
    {
        foreach (var definition in definitions) ctes.Add(definition.Id, definition.Name);
    }

    private void Bind(SqlNode source)
    {
        if (source is JoinedRelationNode group)
        {
            Bind(group.Left);
            Bind(group.Join.Right);
            return;
        }
        var (relation, name) = source switch
        {
            TableNode t => (t.Relation, t.Alias is null ? t.Name.Slice(t.Name.Segments.Length - 1, 1) : new([t.Alias])),
            DerivedTableNode t => (t.Relation, new SqlName([t.Alias])),
            CteReferenceNode t => (t.Relation, new SqlName([t.Alias])),
            RelationDecorationNode t => (t.Relation, new SqlName([t.Alias])),
            DataChangeDeltaNode t => (t.Relation, new SqlName([t.Alias])),
            SqlFragmentTableNode t => (t.Relation, new SqlName([t.Alias])),
            TableFunctionNode t => (t.Relation, new SqlName([t.Alias])),
            JsonTableNode t => (t.Relation, new SqlName([t.Alias])),
            XmlTableNode t => (t.Relation, new SqlName([t.Alias])),
            _ => throw new KordaOrmException("KORM-SCOPE-001", "Render", "Unknown relation declaration.")
        };
        if (!relations.TryAdd(relation, name))
            throw new KordaOrmException("KORM-SCOPE-002", "Render", "Duplicate relation in the current scope.");
    }

    internal SqlName Relation(RelationId id)
    {
        if (relations.TryGetValue(id, out var name)) return name;
        var inherited = parent?.Relation(id) ?? throw Unbound();
        if (relations.Values.Any(local => local.Segments.SequenceEqual(inherited.Segments)))
            throw new KordaOrmException("KORM-SCOPE-001", "Render", "A local relation shadows the referenced outer name.");
        return inherited;
    }

    internal string Cte(CteId id) => ctes.TryGetValue(id, out var name) ? name : parent?.Cte(id) ?? throw Unbound();

    internal static KordaOrmException Unbound() =>
        new("KORM-SCOPE-001", "Render", "The requested relation has no visible SQL declaration.");
}
