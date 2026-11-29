using System.Globalization;
using Korda.Orm;

internal static class ReferenceCases
{
    internal static void Run(string output)
    {
        var parents = Table.Define(Sql.Name("parent_rows"), [new(["region","id"],true,true)]);
        var children = Table.Define(Sql.Name("child_rows"));
        var id = parents.Column("id", SqlTypes.Int32);
        var region = parents.Column("region", SqlTypes.Int32);
        var childId = children.Column("id", SqlTypes.Int32);
        var linked = children.Column("parent_id", SqlTypes.NullableInt32);
        var childRegion = children.Column("region", SqlTypes.Int32);
        var parentRows = Sql.TableRow(parents, Sql.SelectDynamic(id,region).Projection);
        var childRows = Sql.TableRow(children, Sql.SelectDynamic(childId,linked,childRegion).Projection);
        var constraint = Sql.ForeignKey(new IField[] {childRegion,linked}.AsEnumerable()).References(parents,region,id);
        var key = constraint.RecordReference(childRows,parentRows);

        SqlTableRecord<DynamicRecord> Child(int keyId, int? pid, int area) => childRows.Record(new(childRows.Query().Projection.Shape,
            [DynamicCells.Create(SqlTypes.Int32,keyId), DynamicCells.Create(SqlTypes.NullableInt32,pid), DynamicCells.Create(SqlTypes.Int32,area)]));
        SqlTableRecord<DynamicRecord> Parent(int keyId, int area) => parentRows.Record(new(parentRows.Query().Projection.Shape,
            [DynamicCells.Create(SqlTypes.Int32,keyId), DynamicCells.Create(SqlTypes.Int32,area)]));
        var c1 = Child(10,1,7); var c2 = Child(11,2,7); var cNull = Child(20,null,7);
        var p1 = Parent(1,7); var p2 = Parent(2,7);
        var input = new[] { c1,c1,c2,cNull };
        var manyParents = input.Parents(key);
        input[2] = cNull;
        var calls = 0;
        IEnumerable<SqlTableRecord<DynamicRecord>> Once()
        {
            if (++calls != 1) throw new Exception("The enumerable was consumed twice.");
            yield return p1; yield return p2; yield return p1;
        }
        var manyChildren = Once().Children(key);
        if (calls != 1 || key.Children(p1).Id == p1.Children(key).Id) throw new Exception("Relation freshness or record enumeration.");
        var wrongTable = Table.Define(Sql.Name("child_rows"));
        var wrongRows = Sql.TableRow(wrongTable,Sql.SelectDynamic(wrongTable.Column("id",SqlTypes.Int32)).Projection);
        Reject("KORM-SCOPE-001", () => constraint.RecordReference(wrongRows,parentRows));
        Reject("KORM-SCOPE-001", () => key.Parent(p1));
        Reject("KORM-QUERY-002", () => Sql.Unique(Sql.Name("region")).RecordReference(childRows,parentRows));
        var incomplete = Sql.TableRow(children,Sql.SelectDynamic(childId).Projection);
        Reject("KORM-QUERY-002", () => constraint.RecordReference(incomplete,parentRows));
        Reject("KORM-QUERY-002", () => key.Parent(incomplete.Record(new(incomplete.Query().Projection.Shape,[DynamicCells.Create(SqlTypes.Int32,10)]))));
        var absent = Table.Define(Sql.Name("missing_key"));
        var missing = absent.Column("region",SqlTypes.Int32);
        var absentRows = Sql.TableRow(absent,Sql.SelectDynamic(missing).Projection);
        Reject("KORM-QUERY-002", () => Sql.ForeignKey(childRegion).References(absent,missing).RecordReference(childRows,absentRows));

        var altered = children.Column("region", SqlTypes.Int32, "unrelated-conversion");
        var wrongConversion = Sql.TableRow(children, Sql.SelectDynamic(childId, linked, altered).Projection);
        Reject("KORM-QUERY-002", () => constraint.RecordReference(wrongConversion, parentRows));
        var duplicate = Table.Define(Sql.Name("same_prefix"), [new(["region","a"],true,true),new(["region","b"],false,true)]);
        var otherRegion = duplicate.Column("region",SqlTypes.Int32);
        var ambiguousRows = Sql.TableRow(duplicate,Sql.SelectDynamic(otherRegion).Projection);
        Reject("KORM-QUERY-002", () => Sql.ForeignKey(childRegion).References(duplicate,otherRegion).RecordReference(childRows,ambiguousRows));

        // The source uses the referenced key's own order and, for a shorter foreign key, its leading prefix.
        var shorter = Sql.ForeignKey(childRegion).References(parents,region).RecordReference(childRows,parentRows);
        var reverse = Sql.ForeignKey(new IField[]{childRegion,linked}.AsEnumerable()).References(parents,id,region).RecordReference(childRows,parentRows);
        foreach (var family in new[] { DatabaseFamily.Sqlite,DatabaseFamily.PostgreSql,DatabaseFamily.MySql,DatabaseFamily.MariaDb })
        {
            var lines = new List<string>();
            void Emit(string name, DerivedTable<DynamicRecord> relation)
            {
                var outputId = relation.Column("id",SqlTypes.Int32);
                var query = Sql.Select(outputId).From(relation).OrderBy(outputId.Asc());
                QueryValidator.Validate(query.Node);
                var fixture = new Leaf(family);
                var sql = fixture.Render(query.Node);
                var reader = new BoundIntegers();
                foreach (var occurrence in fixture.Parameters)
                    query.Captured.Accept(occurrence,reader);
                lines.Add(string.Join("\t",name,string.Join(",",reader.Values),sql));
            }
            Emit("one-parent",c1.Parent(key)); Emit("many-parents",manyParents);
            Emit("null-parent",key.Parents(cNull)); Emit("empty",key.Parents(Array.Empty<SqlTableRecord<DynamicRecord>>()));
            Emit("one-child",p2.Children(key)); Emit("many-children",manyChildren);
            Emit("parent-params",key.Parents(c1,c2)); Emit("child-params",key.Children(p1,p2));
            var schema = Sql.Schema("fixture").WithContents([parentRows.Describe(),childRows.Describe([constraint])]);
            var physical = schema.GetTable("parent_rows")!;
            var typedId = physical.RecordType.Field<int>(Sql.Name("parent_rows","id"))!;
            var lookup = Sql.SelectDynamic(typedId).From(physical.Table).Where(typedId.Eq(Sql.Value(2))).AsTable("metadata_result");
            Emit("schema-lookup",lookup);
            Emit("large-list",shorter.Parents(Enumerable.Repeat(c1,1100)));
            Emit("short-key",shorter.Parent(c1)); Emit("referenced-order",reverse.Parent(c1));
            File.WriteAllLines(Path.Combine(output,"references-"+family+".tsv"),lines);
        }
    }

    private static void Reject(string code, Action action)
    {
        try { action(); } catch (KordaOrmException e) when (e.Code == code) { return; }
        throw new InvalidOperationException("Expected " + code);
    }

    private sealed class BoundIntegers : IParameterValueVisitor
    {
        internal List<string> Values { get; } = [];
        public void Visit<T>(SqlType<T> type, T value, ParameterOccurrence occurrence) =>
            Values.Add(value switch { null => "NULL", int n => n.ToString(CultureInfo.InvariantCulture), _ => throw new Exception("Unexpected fixture cell.") });
    }
}
