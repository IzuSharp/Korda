using Korda.Orm;

internal static class RowCases
{
    internal static void Run(string output)
    {
        var a = Sql.Literal<int?>(1, SqlTypes.NullableInt32);
        var b = Sql.Literal<int?>(2, SqlTypes.NullableInt32);
        var missing = Sql.Literal<int?>(null, SqlTypes.NullableInt32);
        var left = Sql.Row(a, missing);
        var recordFields = left.Record(new Row<int?,int?>(8,null));
        if (recordFields.Field1() != a || recordFields.ValuesRow.Node.Items[0] is not ParameterNode ||
            recordFields.FieldsRow != left) throw new Exception("Declared record fields and captured values are distinct");
        var calls = new List<int>();
        var records = SqlRows.ToRowList(new[]{1,2}, v=>{calls.Add(10*v+1);return a;}, v=>{calls.Add(10*v+2);return b;});
        if (records.Length!=2 || records[0].Field1()!=a || !calls.SequenceEqual([11,12,21,22]))
            throw new Exception("Collector evaluation order");
        var mapped = left.Mapping(new SqlRowMapping<Row<int?,int?>,string>("fixture.constructor"));
        if (mapped.Node is not NestedRowNode { Shape: {MappingId:"fixture.constructor", JsonMembers.Length:2} })
            throw new Exception("Generated mapping identity and typed cell order");
        var sql = Sql.Select(a, missing);
        if (!ReferenceEquals(left.Field1(), a) || !ReferenceEquals(left.Field2(), missing) ||
            !left.Fields().SequenceEqual([a, missing]) || left.Size() != 2) throw new Exception("Fixed field positions");
        var raw = new byte[] { 0,255 };
        var typed = Sql.RowValues(raw, 3);
        raw[1] = 4;
        if (typed.Node.Types[0] != SqlTypes.Binary.Descriptor || typed.Node.Items is not [ParameterNode, ParameterNode])
            throw new Exception("Value construction must retain each declared type and separate slots");
        var table = Table.Define(Sql.Name("fixture"));
        var other = table.As("other");
        var tabA = Sql.TableRow(table, Sql.Project<int>(table.Column("a",SqlTypes.Int32)));
        var tabB = Sql.TableRow(other, Sql.Project<int>(other.Column("a",SqlTypes.Int32)));
        if (tabA.Eq(tabB).Node is not RowCompareNode || tabA.Ne(tabB).Node is not RowCompareNode ||
            tabA.AsMultiset("bag").Node is not AliasNode { Expression: NestedMultisetNode }) throw new Exception("Declared table rows");
        Reject("KORM-SCOPE-001", () => Sql.TableRow(table,Sql.Project<int>(other.Column("a",SqlTypes.Int32))));
        var tableField = tabA.AsField("fixture.table");
        if (tableField.Table != table || tableField.Field.GetRow().Types.Length != 1) throw new Exception("Table-as-field origin");
        var captured1 = Sql.Value(41); var captured2 = Sql.Value(99);
        var greater = Sql.Row(captured1,captured2).Gt(Sql.Row(Sql.Literal(4),Sql.Literal(4)));
        var original = (RowCompareNode)greater.Node;
        var inverse = (RowCompareNode)greater.Converse().Node;
        if (inverse.Comparison != ComparisonKind.Lt || inverse.Left != original.Right || inverse.Right != original.Left)
            throw new Exception("Row converse");
        var item = Sql.Row(captured1,captured2).IsNotNull().GetNullTestRow().Field(0, SqlTypes.Int32);
        var sibling = (ParameterNode)captured2.Node;
        Reject("KORM-BIND-001", () => item.Captured.Accept(new(sibling.Slot,-1,0,"sibling",sibling.Type),new ReadCell()));
        var bagSource = Sql.Select(captured1,captured2);
        var model = Sql.Multiset(bagSource).GetMultisetSource();
        if (!ReferenceEquals(model.AsQuery(bagSource.Projection).Node,bagSource.Node) || model.Fields.Types.Length != 2 ||
            Sql.MultisetAgg(captured1,captured2).GetRow().Field(1,SqlTypes.Int32).Node != captured2.Node)
            throw new Exception("Original row and multiset query operands");
        Reject("KORM-QUERY-002", () => model.AsQuery(Sql.Select(captured2,captured1).Projection));
        var kt = Table.Define(Sql.Name("with_key"),[new(["b","a"],true,true,false)]);
        var ka = kt.Column("a",SqlTypes.Int32); var kb=kt.Column("b",SqlTypes.Int32);
        var kq = Sql.SelectDynamic(ka,kb);
        var kr = Sql.TableRow(kt,kq.Projection).Record(new(kq.Projection.Shape,[DynamicCells.Create(SqlTypes.Int32,1),DynamicCells.Create(SqlTypes.Int32,2)]));
        var ks = kr.Key();
        if (kr.Table != kt || !ks.FieldsRow.Fields().SequenceEqual([kb,ka]) ||
            ks.ValuesRow.Node.Items is not [ParameterNode,ParameterNode]) throw new Exception("Qualified typed key order");
        var snapshots = 0;
        var declared = SqlTypes.Define<byte[]>(SqlTypes.Binary.Descriptor, original => { snapshots++; return (byte[])original.Clone(); });
        var blob = table.Column("blob", declared);
        IField[] handles = [a, blob];
        var variable = Sql.Row(handles);
        handles[1] = missing;
        var value = new byte[] { 0, 255 };
        var comparison = variable.Eq(new object?[] { null, value });
        value[1] = 7;
        if (comparison.Node is not RowCompareNode { Right.Items: [ParameterNode first, ParameterNode second] } ||
            variable.Fields()[1] != blob || snapshots == 0) throw new Exception("Variable degree observes declared fields and snapshot callback.");
        var reader = new ReadCell();
        comparison.Captured.Accept(new(first.Slot,-1,0,"a",first.Type), reader);
        if (reader.Value != null || first.Type != SqlTypes.NullableInt32.Descriptor) throw new Exception("Typed NULL was lost.");
        comparison.Captured.Accept(new(second.Slot,-1,1,"b",second.Type), reader);
        if (reader.Value is not byte[] bytes || !bytes.SequenceEqual(new byte[] {0,255})) throw new Exception("Input mutated the captured bytes.");
        var legacy = new RowExpressionN(variable.Node, variable.Captured);
        if (legacy.Eq(variable).Node is not RowCompareNode || legacy.Degree != 2) throw new Exception("Legacy typed row operator");
        Reject("KORM-QUERY-002", () => legacy.Eq(new object?[] {null, value}));
        Reject("KORM-TYPE-003", () => Sql.RowValues(new object?[] {new Uri("https://example.invalid")}));
        Reject("KORM-QUERY-002", () => variable.Eq(new object?[] {1}));
        var record = new DynamicRecord(Sql.SelectDynamic(a,blob).Projection.Shape,
            [DynamicCells.Create(SqlTypes.NullableInt32,(int?)null),DynamicCells.Create(declared,value)]);
        if (variable.Between(record).And(record).Node is not BetweenNode) throw new Exception("Variable degree multi-stage range");
        var staged = left.Between(1, 2).And(3, 4);
        if (staged.Node is not BetweenNode || left.Compare(ComparisonKind.Ge, 3, 4).Node is not RowCompareNode ||
            left.Eq(a, b).Node is not RowCompareNode || left.NotIn().Node is not TruthNode { Value:true })
            throw new Exception("Row operands and inclusive range grammar");
        var conditions = new[]
        {
            left.Eq(sql), left.IsDistinctFrom(sql), left.IsNotDistinctFrom(sql),
            left.IsNull(), left.IsNotNull(), left.Lt(Sql.Select(b,missing)), left.Eq(a,b),
            Sql.Row(a,b).In(Sql.Select(a,b)), Sql.Row(a,b).NotIn(Sql.Select(a,b).Where(Sql.False())),
            Sql.Row(missing,missing).IsNull(), Sql.Row(a,b).IsNotNull(),
            Sql.Row(a,b).Between(Sql.Row(a,a), Sql.Row(b,b)),
            Sql.Row(a,b).BetweenSymmetric(Sql.Row(b,b), Sql.Row(a,a)),
            Sql.Row(a,b).NotBetween(Sql.Row(a,a), Sql.Row(b,b)),
            Sql.Row(a,b).Overlaps(Sql.Row(b,b)), Sql.Row(a,a).Overlaps(Sql.Row(b,b)),
            Sql.Row(a,missing).Overlaps(Sql.Row(a,b))
        };
        foreach (var family in new[] {DatabaseFamily.PostgreSql, DatabaseFamily.Sqlite, DatabaseFamily.MySql, DatabaseFamily.MariaDb})
        {
            var writer = new Leaf(family);
            var projs = conditions.Select(c => writer.Render(c.Node))
                .Select(c => "CASE WHEN " + c + " THEN 't' WHEN NOT " + c + " THEN 'f' ELSE 'u' END");
            File.WriteAllText(Path.Combine(output, "rows-" + family + ".sql"), "SELECT " + string.Join(", ",projs) + ";");
        }
    }

    private sealed class ReadCell : IParameterValueVisitor
    {
        internal object? Value { get; private set; }
        public void Visit<T>(SqlType<T> type, T value, ParameterOccurrence occurrence) => Value = value;
    }
    private static void Reject(string code, Action action)
    {
        try { action(); } catch (KordaOrmException ex) when (ex.Code == code) { return; }
        throw new Exception("Expected " + code);
    }
}
