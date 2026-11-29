using Korda.Orm;

internal static class OptionalCases
{
    internal static void Run(string output)
    {
        var child = Table.Define(Sql.Name("optional_child"), [new(["child_id"],true,true,false)]);
        var key = child.Column("child_id", SqlTypes.Int32);
        var payload = child.Column("payload",SqlTypes.NullableText);
        var projection = Sql.Project<string?>(payload);
        var closed = SqlTypes.Define<int>(new(new("nested.optional"),typeof(int),SqlNullability.NonNull,new()), static i=>i);
        var keyed = SqlSemanticBuilder.OptionalRow(projection, closed, child, key, "fixture.optional");
        var all = SqlSemanticBuilder.OptionalRow(projection, closed, null, null, "fixture.optional");
        var shape = ((NestedOptionalRowNode)keyed.Node).Shape;
        if (shape.RowColumns is not [{Ordinal:0,Type:{Id.Value:"int64",Nullability:SqlNullability.NonNull}},
            {Ordinal:1,Type.Nullability:SqlNullability.Nullable}] || shape.RowMembers is not [{Name:"payload",FirstOrdinal:1}] ||
            shape.JsonMembers is not [{CellIndex:0,Name:"payload"}]) throw new Exception("Physical presence and logical payload");
        var outer = (NestedRowNode)Sql.RowAsField(Sql.Project<Row<int,int>>(keyed.As("child"), Sql.Literal(1).As("count"))).Node;
        if (outer.Shape.RowMembers is not [{Name:"child",Kind:ResultMemberKind.OptionalRow,FirstOrdinal:0,Width:2},
            {Name:"count",FirstOrdinal:2,Width:1}] || outer.Shape.JsonMembers[0].Nested != shape)
            throw new Exception("Recursive physical width or logical child identity");
        Reject("KORM-MODEL-001", () => _=shape with {Presence=NestedPresencePolicy.Required});
        Reject("KORM-MODEL-001", () => _=shape with {RowMembers=[shape.RowMembers[0] with {FirstOrdinal=0}]});
        Reject("KORM-MODEL-001", () => _=new ResultShape(shape.RowColumns,shape.RowMembers));
        Reject("KORM-NESTED-001", () => SqlSemanticBuilder.OptionalRow(projection,closed,child,payload,"invalid"));
        Reject("KORM-NESTED-001", () => SqlSemanticBuilder.OptionalRow(Sql.Project<int>(Table.Define(Sql.Name("other")).Column("id", SqlTypes.Int32)),closed,child,key,"wrong-scope"));
        foreach (var family in new[] {DatabaseFamily.PostgreSql,DatabaseFamily.Sqlite,DatabaseFamily.MySql,DatabaseFamily.MariaDb})
        {
            var writer=new Leaf(family);
            var setup="CREATE TEMPORARY TABLE optional_parent(author_key integer); CREATE TEMPORARY TABLE optional_child(child_id integer,payload varchar(20)); " +
                "INSERT INTO optional_parent VALUES(1),(2),(3); INSERT INTO optional_child VALUES(1,NULL),(2,'seen'); ";
            var sql=setup+"SELECT "+writer.Render(keyed.Node)+", "+writer.Render(all.Node)+
                " FROM optional_parent LEFT JOIN optional_child ON optional_child.child_id=optional_parent.author_key ORDER BY optional_parent.author_key;";
            File.WriteAllText(Path.Combine(output,"optional-"+family+".sql"),sql);
        }
    }
    private static void Reject(string code, Action act)
    {
        try { act(); }
        catch (KordaOrmException e) when(e.Code==code) {return;}
        catch (ArgumentException e) when(Equals(e.Data["KordaCode"],code)) {return;}
        throw new Exception("Expected "+code);
    }
}
