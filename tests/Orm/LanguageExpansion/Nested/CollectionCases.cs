using System.Collections.Immutable;
using Korda.Orm;

internal static class CollectionCases
{
    internal static void Run(string directory)
    {
        var books = Table.Define(Sql.Name("books"));
        var authors = Table.Define(Sql.Name("authors"));
        var id = books.Column("id", SqlTypes.Int32);
        var parent = books.Column("author_id", SqlTypes.Int32);
        var sort = books.Column("seq", SqlTypes.Int32);
        var author = authors.Column("id", SqlTypes.Int32);
        var empty = Sql.Select(id).From(books).Where(Sql.False());
        var ordered = Sql.Select(id).From(books).Where(parent.Eq(author)).OrderBy(id.Asc(), sort.Asc());
        var agg = Sql.MultisetAgg(id);
        var replacement = agg.WithAggregateFields([sort]);
        Check(agg.GetAggregateFields() is [var original] && ReferenceEquals(original.AsField(SqlTypes.Int32).Node, id.Node) &&
            replacement.GetAggregateFields() is [var updated] && ReferenceEquals(updated.AsField(SqlTypes.Int32).Node, sort.Node),
            "A fixed multiset retains its original field when a copy replaces that field.");
        Reject("KORM-TYPE-003", () => agg.WithAggregateFields([id, sort]));
        var aggNode = (AggregateCallNode)agg.Node;
        Check(SqlSemanticBuilder.RequireCollectionShape(aggNode).JsonMembers is [{ Name: "Value1" }], "typed row shape");
        var changed = aggNode with { Arguments = [Sql.Literal("bad", SqlTypes.Text).Node] };
        Reject("KORM-NESTED-001", () => SqlSemanticBuilder.RequireCollectionShape(changed));
        Reject("KORM-NESTED-001", () => SqlSemanticBuilder.RequireCollectionShape(aggNode with { CollectionShape = null }));
        Reject("KORM-NESTED-001", () => _ = aggNode with { Operation = AggregateId.Count, CollectionShape = aggNode.CollectionShape });
        var row = Sql.RowAsField(Sql.Project<Row<int,int>>(id, sort));
        Check(row.Node is NestedRowNode { Items.Length: 2, Shape.JsonMembers.Length: 2 }, "nested row arity");
        Reject("KORM-NESTED-004", () => Sql.Collect(empty));
        var orderedField = Sql.Collect(ordered);
        var outer = Sql.Select(author, orderedField).From(authors).OrderBy(author.Asc());
        QueryValidator.Validate(outer.Node);
        Reject("KORM-SCOPE-001", () => QueryValidator.Validate(Sql.Select(orderedField).Node));
        var misplaced = ((NestedMultisetNode)orderedField.Node) with { Order = [] };
        Reject("KORM-NESTED-004", () => QueryValidator.ValidateExpression(misplaced, [authors.Id], [], "Collection"));
        var limited = Sql.Collect(Sql.Select(id).From(books).OrderBy(sort.Desc()).LimitLiteral(2));
        var set = Sql.Multiset(Sql.Select(Sql.Literal(9, SqlTypes.Int32)).UnionAll(Sql.Select(Sql.Literal(9, SqlTypes.Int32))));
        var recursive = Sql.Multiset(Sql.Select(row.As("row"), orderedField.As("children")).From(books).LimitLiteral(1));
        var nested = (NestedMultisetNode)recursive.Node;
        Check(nested.Shape is { RowColumns.Length: 3, JsonMembers.Length: 2 } &&
            nested.Shape.JsonMembers[0] is { Kind: ResultMemberKind.RequiredRow, Nested.RowColumns.Length: 2 } &&
            nested.Shape.JsonMembers[1] is { Kind: ResultMemberKind.Collection, Nested.RowColumns.Length: 1 }, "nested JSON arity and physical widths");
        var constants = Sql.RowAsField(Sql.Project<Row<int,int>>(Sql.Literal(1, SqlTypes.Int32), Sql.Literal(2, SqlTypes.Int32)));
        var compound = Sql.Multiset(Sql.Select(constants.As("pair"), set.As("repeated")));
        foreach (var family in new[] { DatabaseFamily.PostgreSql, DatabaseFamily.Sqlite, DatabaseFamily.MySql, DatabaseFamily.MariaDb })
        {
            var writer = new Leaf(family);
            var declaration = Sql.Project<int>(Sql.Literal(0).As("cell"));
            var typed = Sql.ResultQuery(writer.Profile, "SELECT 17 AS cell", declaration);
            var combined = typed.UnionAll(Sql.Select(Sql.Literal(18).As("cell")));
            var bag = Sql.Multiset(combined);
            var recovered = bag.GetMultisetSource().AsQuery(combined.Projection);
            Check(ReferenceEquals(recovered.Node, combined.Node), "declared set source changed during multiset replay");
            File.WriteAllText(Path.Combine(directory, "declared-set-" + family + ".sql"), "SELECT " + writer.Render(bag.Node));
            File.WriteAllLines(Path.Combine(directory, "collection-" + family + ".sql"),
                [writer.Render(outer.Node) + ";", "SELECT " + writer.Render(limited.Node) + ";",
                 "SELECT " + writer.Render(Sql.Multiset(empty).Node) + ";", "SELECT " + writer.Render(set.Node) + ";", "SELECT " + writer.Render(compound.Node) + ";"]);
        }
        var distinct = Sql.Select(Sql.MultisetAggDistinct(id)).From(books);
        foreach (var family in new[] { DatabaseFamily.PostgreSql, DatabaseFamily.Sqlite })
            File.WriteAllText(Path.Combine(directory, "distinct-" + family + ".sql"), new Leaf(family).Render(distinct.Node) + ";");
        foreach (var family in new[] { DatabaseFamily.MySql, DatabaseFamily.MariaDb })
            DistinctMultisetCases.Write(directory, family);
        var guarded = Sql.Select(Sql.MultisetAgg(Sql.Project<int>(id), budget: new(2, 100, 3))).From(books);
        File.WriteAllText(Path.Combine(directory, "budget.sql"), new Leaf(DatabaseFamily.MariaDb).Render(guarded.Node) + ";");
    }
    private static void Check(bool result, string message) { if (!result) throw new Exception(message); }
    private static void Reject(string code, Action act)
    {
        try { act(); } catch (KordaOrmException ex) when (ex.Code == code) { return; }
        throw new Exception("Expected " + code);
    }
}

internal sealed partial class Leaf
{
    private readonly Dictionary<RelationId,string> aliases = [];
    private void WriteQuery(SelectNode query)
    {
        var previous = new Dictionary<RelationId,string>(aliases);
        if (query.From is TableNode t) aliases[t.Relation] = t.Alias ?? t.Name.Segments[^1];
        if (query.From is DerivedTableNode d) aliases[d.Relation] = d.Alias;
        Write(query.Distinct.Kind == SelectDistinctKind.Distinct ? "SELECT DISTINCT " : "SELECT ");
        for (int i = 0; i < query.Projection.Length; i++)
        {
            if (i > 0) Write(", ");
            Visit(query.Projection[i].Expression, 0); Write(" AS " + Quote(new([query.Projection[i].Alias])));
        }
        if (query.From is not null) { Write(" FROM "); Visit(query.From, 0); }
        if (query.Where is not null) { Write(" WHERE "); Visit(query.Where, 0); }
        for (int i = 0; i < query.GroupBy.Length; i++)
        {
            Write(i == 0 ? " GROUP BY " : ", "); Visit(query.GroupBy[i], 0);
        }
        for (int i = 0; i < query.OrderBy.Length; i++)
        {
            var key = query.OrderBy[i]; Write(i == 0 ? " ORDER BY " : ", ");
            Visit(key.Expression, 0); Write(key.Direction == SortDirection.Ascending ? " ASC" : " DESC");
        }
        if (query.Limit is not null) { Write(" LIMIT "); Visit(query.Limit, 0); }
        aliases.Clear(); foreach (var pair in previous) aliases.Add(pair.Key, pair.Value);
    }
    private bool TryCollectionNode(SqlNode node)
    {
        switch(node)
        {
            case NestedRowNode r: MultisetAggregateWriter.WriteRow(r, this); return true;
            case SqlFragmentQueryNode declared: SqlFragmentWriter.WriteQuery(declared, this); return true;
            case SqlFragmentNode fragment: SqlFragmentWriter.Write(fragment, this); return true;
            case NestedMultisetNode c: MultisetQueryWriter.Write(c, this); return true;
            case AggregateCallNode a: MultisetAggregateWriter.Write(a, this); return true;
            case OverNode o when MultisetQueryWriter.TryWriteWindow(o, this): return true;
            case NotNode negated: Write("(NOT "); Visit(negated.Expression, 0); Write(")"); return true;
            case PredicateNode predicate when AtomSqlWriter.TryWrite(predicate, this): return true;
            case BetweenNode range when AtomSqlWriter.TryWrite(range, this): return true;
            case BetweenNode range:
                Write("("); Visit(range.Value, 0); Write(range.Negated ? " NOT BETWEEN " : " BETWEEN ");
                Visit(range.Lower, 0); Write(" AND "); Visit(range.Upper, 0); Write(")"); return true;
            case SelectNode s: WriteQuery(s); return true;
            case TableNode t: Write(Quote(t.Name)); if (t.Alias is not null) Write(" AS " + Quote(new([t.Alias]))); return true;
            case DerivedTableNode d: Write("("); Visit(d.Query, 0); Write(") AS " + Quote(new([d.Alias]))); return true;
            case ColumnNode c: Write(aliases.TryGetValue(c.Relation, out var alias) ? Quote(new([alias,c.Name.Segments[^1]])) : Quote(c.Name)); return true;
            case TruthNode t: Write(t.Value == true ? "TRUE" : t.Value == false ? "FALSE" : "NULL"); return true;
            case CompareNode { Comparison: ComparisonKind.Eq } c: Visit(c.Left,0); Write(" = "); Visit(c.Right,0); return true;
            case SetNode { Operation: SetOperationKind.UnionAll } s: Visit(s.Left, 0); Write(" UNION ALL "); Visit(s.Right,0); return true;
            default: return false;
        }
    }
}
