namespace Korda.Orm;

// Independent C# lexical binding for the scope entry/exit semantics of jOOQ AbstractContext
// and DefaultRenderContext.scopeEnd0, 3.21.10 (3c58109e7ab69772de75e640852935ee7e284177).
internal sealed class ScopeFrame(ScopeFrame? parent, SqlProfile profile)
{
    private readonly Dictionary<RelationId, SqlName> relations = [];
    private readonly Dictionary<CteId, string> ctes = [];
    private readonly Dictionary<RelationId, TableNode> readTables = [];
    private readonly HashSet<string> relationNames = new(StringComparer.Ordinal);
    private readonly HashSet<string> cteNames = new(StringComparer.Ordinal);

    private bool singleTarget;
    internal RelationId? UnqualifiedTarget { get; private init; }

    internal static ScopeFrame? Enter(SqlNode node, ScopeFrame? parent, SqlProfile profile)
    {
        if (node is ReturningProjectionNode { Image: null } returning)
        {
            CheckResultNames(returning.Items.Select(p => p.Alias), profile);
            if (parent?.singleTarget == true || profile.Family == DatabaseFamily.Sqlite)
                return new ScopeFrame(parent, profile) { UnqualifiedTarget = returning.Target };
        }
        if (node is not (SelectNode or SetNode or TableProjectionNode or DmlNode)) return parent;
        var frame = new ScopeFrame(parent, profile);
        switch (node)
        {
            case TableProjectionNode projection:
                frame.Bind(projection.Source);
                break;
            case SelectNode select:
                CheckResultNames(select.Projection.Select(p => p.Alias), profile);
                frame.Definitions(select.Ctes);
                if (select.From is not null) frame.Bind(select.From, read: true);
                foreach (var join in select.Joins) frame.Bind(join.Right, read: true);
                break;
            case SetNode set:
                frame.Definitions(set.Ctes);
                break;
            case DmlNode mutation:
                frame.singleTarget = mutation is InsertNode or UpdateNode { From.IsEmpty: true } or DeleteNode { Using.IsEmpty: true };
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
        foreach (var definition in definitions)
        {
            if (!cteNames.Add(ComparisonKey(definition.Name)) || !ctes.TryAdd(definition.Id, definition.Name))
                throw DuplicateName();
        }
    }

    private void Bind(SqlNode source, bool read = false)
    {
        if (source is JoinedRelationNode group)
        {
            Bind(group.Left, read);
            Bind(group.Join.Right, read);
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
        if (!relationNames.Add(RelationKey(name)) || !relations.TryAdd(relation, name)) throw DuplicateName();
        if (read && source is TableNode table) readTables.Add(relation, table);
    }

    private bool HasCte(string name) => cteNames.Contains(ComparisonKey(name)) || parent?.HasCte(name) == true;

    internal TableNode? ReadTable(RelationId id)
    {
        TableNode? table = relations.ContainsKey(id) ? readTables.GetValueOrDefault(id) : parent?.ReadTable(id);
        return table?.Name.Segments.Length == 1 && HasCte(table.Name.Segments[0]) ? null : table;
    }

    internal SqlName Relation(RelationId id)
    {
        if (relations.TryGetValue(id, out var name)) return name;
        var inherited = parent?.Relation(id) ?? throw Unbound();
        if (relationNames.Contains(RelationKey(inherited)))
            throw new KordaOrmException("KORM-SCOPE-001", "Render", "A local relation shadows the referenced outer name.");
        return inherited;
    }

    internal string Cte(CteId id)
    {
        if (ctes.TryGetValue(id, out var name)) return name;
        var inherited = parent?.Cte(id) ?? throw Unbound();
        if (cteNames.Contains(ComparisonKey(inherited)))
            throw new KordaOrmException("KORM-SCOPE-001", "Render", "A local CTE shadows the referenced outer name.");
        return inherited;
    }

    // SQLite's quoted identifiers fold ASCII letters only. PostgreSQL folds bare
    // relation names, while preserving the spelling of explicitly quoted names.
    private string RelationKey(SqlName name) =>
        profile.Family == DatabaseFamily.PostgreSql && name.IsBare(0)
            ? FoldAscii(name.Segments[0]) : ComparisonKey(name.Segments[0]);

    private string ComparisonKey(string name) =>
        profile.Family == DatabaseFamily.Sqlite ||
        profile.Family is DatabaseFamily.MySql or DatabaseFamily.MariaDb &&
            profile.Settings.GetValueOrDefault("lower_case_table_names") is "1" or "2" ? FoldAscii(name) : name;

    private static void CheckResultNames(IEnumerable<string> names, SqlProfile profile)
    {
        if (profile.Family == DatabaseFamily.PostgreSql) return;
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var name in names)
            if (!seen.Add(FoldAscii(name))) throw DuplicateName();
    }

    private static string FoldAscii(string name) => string.Create(name.Length, name,
        static (result, value) =>
        {
            for (int i = 0; i < value.Length; i++)
                result[i] = value[i] is >= 'A' and <= 'Z' ? (char)(value[i] + ('a' - 'A')) : value[i];
        });

    private static KordaOrmException DuplicateName() =>
        new("KORM-SCOPE-002", "Render", "A SQL identifier occurs twice in the same scope.");

    internal static KordaOrmException Unbound() =>
        new("KORM-SCOPE-001", "Render", "The requested relation has no visible SQL declaration.");
}
