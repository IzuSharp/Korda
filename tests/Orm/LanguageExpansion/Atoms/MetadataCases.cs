using Korda.Orm;

internal static class MetadataCases
{
    internal static void Verify(string directory)
    {
        var declaredCollation = Sql.Collation(Sql.Name("schema", "case.sensitive"));
        Check(declaredCollation.Name.Segments.SequenceEqual(["schema", "case.sensitive"])
            && declaredCollation.GetName() == "case.sensitive");
        var table = Table.Define(Sql.Name("s", "books")).As("b");
        var id = table.Column("id", SqlTypes.Int32);
        var title = table.Column("title", SqlTypes.Text);
        var price = table.Column("price", SqlTypes.Decimal);
        var star = table.Asterisk(id, title, price);
        var first = star.Except(Sql.Name("b", "title"));
        var second = first.Except("price");
        Check(second.Fields.SequenceEqual([id]) && second.ExcludedFields.SequenceEqual([title, price])
            && star.Fields.Length == 3 && first.ExcludedFields.Length == 1 && first.Qualifier == table);
        Check(star.Except((IEnumerable<IField>)[id]).Fields.SequenceEqual([title, price]));
        Fails("KORM-SCOPE-001", () => star.Except(Sql.Name("books", "title")));
        Fails("KORM-SCOPE-001", () => star.Except(title, title));
        Fails("KORM-QUERY-002", () => star.Except(id, title, price));
        var other = Table.Define(Sql.Name("u")).Column("id", SqlTypes.Int32);
        var joined = Sql.Asterisk(id, other, price);
        Fails("KORM-SCOPE-001", () => joined.Except("id"));
        Check(joined.Except(Sql.Name("u", "id")).ExcludedFields[0] == other);
        var name = Sql.Name((IEnumerable<string>)["a", "b"]);
        var copy = name.GetName();
        copy[0] = "changed";
        Check(name.Equals(Sql.Name("a", "b")) && name.GetHashCode() == Sql.Name("a", "b").GetHashCode()
            && !name.Equals(Sql.Name("a.b")) && name.CompareTo(Sql.Name("a.b")) == 0
            && name.CompareTo(Sql.Name("z")) < 0 && !name.Empty() && name.First() == "a");
        Check(Sql.QuotedName((IEnumerable<string>)["a", "b"]) == name && Sql.Name(Sql.Name("a"), Sql.Name("b")) == name);
        var query = Sql.Select(id.As("key"), title).From(table);
        var visits = new List<IField>();
        var columns = Sql.Name("q").Fields((f, index) => { visits.Add(f); return "c" + index; });
        Check(title.Field(query.Projection) == title);
        Check(visits.Count == 0 && columns.GetColumnNames().Length == 0);
        var cte = columns.AsMaterialized(query);
        Check(visits.SequenceEqual(query.Projection.Fields) && cte.Node.HasDeclaredColumnNames
            && cte.Node.Columns.Columns.Select(c => c.Alias).SequenceEqual(["c0", "c1"]));
        Check(Sql.Name("q").Fields(f => f == title ? "t" : "i").As(query).Node.Columns.Columns[1].Alias == "t");
        Fails("KORM-SCOPE-002", () => Sql.Name("q").Fields(_ => "same").As(query));
        var reference = cte.As("view");
        var ca = reference.Column("c0", SqlTypes.Int32);
        var cb = reference.Column("c1", SqlTypes.Text);
        Check(reference.Asterisk(ca, cb).Except(Sql.Name("view", "c0")).Fields.SequenceEqual([cb]));
        var captured = Sql.Value("frozen");
        var calls = 0;
        var named = captured.As(f => { calls++; return "nick"; }).Comment(Sql.Comment("details"));
        Check(calls == 1 && named.GetName() == "nick" && named.GetComment() == "details"
            && named.GetAlias() == Sql.Name("nick") && named.GetAliased().Node == captured.Node
            && named.GetAliased().Captured == captured.Captured && named.As(id).GetName() == "id"
            && named.As(Sql.Name("second")).GetComment() == "details" && id.GetComment() == "");
        Check(((IFieldPayload)id.Comment("key")).ColumnSource == ((IFieldPayload)id).ColumnSource);
        Fails("KORM-QUERY-002", () => captured.GetAlias());
        var collated = captured.Collate(Sql.Name("C"));
        Check(collated.GetCollation().Name == Sql.Name("C") && collated.GetCollatedField().Node == captured.Node
            && collated.GetCollatedField().Captured == captured.Captured);
        Fails("KORM-QUERY-002", () => named.GetCollation());

        var one = Sql.Literal(1);
        var txt = Sql.Literal("a");
        var nil = Sql.Literal<int?>(null, SqlTypes.NullableInt32);
        Field<Row<int, string, int?>> typedRow = Sql.RowField(Sql.Row(one, txt, nil));
        var data = new IField[] { nil, txt, one };
        Field<DynamicRecord> erased = Sql.RowField(Sql.Row(data));
        data[0] = txt;
        Check(typedRow.Node is NestedRowNode { Shape.JsonMembers.Length: 3 } scalar && scalar.Items[2].Type == nil.TypeDescriptor
            && erased.Node is NestedRowNode reverse && reverse.Items[0].Expression == nil.Node && reverse.Items[2].Expression == one.Node);
        Check(Sql.RowField(Sql.Row(captured, captured)).Node is NestedRowNode pair && pair.Items[0].Expression == pair.Items[1].Expression);
        var oneOnly = Sql.RowField(Sql.Row(one));
        Check(oneOnly.TypeDescriptor.ClrType == typeof(Row<int>) && oneOnly.Type.IsRecord());
        Check(Sql.RowField(Sql.Row(one, one)).Node is NestedRowNode { Items.Length: 2 });
        Check(Sql.RowField(Sql.Row(one, one, one)).Node is NestedRowNode { Items.Length: 3 });
        Check(Sql.RowField(Sql.Row(one, one, one, one)).Node is NestedRowNode { Items.Length: 4 });
        Check(Sql.RowField(Sql.Row(one, one, one, one, one)).Node is NestedRowNode { Items.Length: 5 });
        Check(Sql.RowField(Sql.Row(one, one, one, one, one, one)).Node is NestedRowNode { Items.Length: 6 });
        Check(Sql.RowField(Sql.Row(one, one, one, one, one, one, one)).Node is NestedRowNode { Items.Length: 7 });
        Check(Sql.RowField(Sql.Row(one, one, one, one, one, one, one, one)).Node is NestedRowNode { Items.Length: 8 });
        Check(Sql.RowField(Sql.Row(one, one, one, one, one, one, one, one, one)).Node is NestedRowNode { Items.Length: 9 });
        Check(Sql.RowField(Sql.Row(one, one, one, one, one, one, one, one, one, one)).Node is NestedRowNode { Items.Length: 10 });
        Check(Sql.RowField(Sql.Row(one, one, one, one, one, one, one, one, one, one, one)).Node is NestedRowNode { Items.Length: 11 });
        Check(Sql.RowField(Sql.Row(one, one, one, one, one, one, one, one, one, one, one, one)).Node is NestedRowNode { Items.Length: 12 });
        Check(Sql.RowField(Sql.Row(one, one, one, one, one, one, one, one, one, one, one, one, one)).Node is NestedRowNode { Items.Length: 13 });
        Check(Sql.RowField(Sql.Row(one, one, one, one, one, one, one, one, one, one, one, one, one, one)).Node is NestedRowNode { Items.Length: 14 });
        Check(Sql.RowField(Sql.Row(one, one, one, one, one, one, one, one, one, one, one, one, one, one, one)).Node is NestedRowNode { Items.Length: 15 });
        Check(Sql.RowField(Sql.Row(one, one, one, one, one, one, one, one, one, one, one, one, one, one, one, one)).Node is NestedRowNode { Items.Length: 16 });
        Check(Sql.RowField(Sql.Row(one, one, one, one, one, one, one, one, one, one, one, one, one, one, one, one, one)).Node is NestedRowNode { Items.Length: 17 });
        Check(Sql.RowField(Sql.Row(one, one, one, one, one, one, one, one, one, one, one, one, one, one, one, one, one, one)).Node is NestedRowNode { Items.Length: 18 });
        Check(Sql.RowField(Sql.Row(one, one, one, one, one, one, one, one, one, one, one, one, one, one, one, one, one, one, one)).Node is NestedRowNode { Items.Length: 19 });
        Check(Sql.RowField(Sql.Row(one, one, one, one, one, one, one, one, one, one, one, one, one, one, one, one, one, one, one, one)).Node is NestedRowNode { Items.Length: 20 });
        Check(Sql.RowField(Sql.Row(one, one, one, one, one, one, one, one, one, one, one, one, one, one, one, one, one, one, one, one, one)).Node is NestedRowNode { Items.Length: 21 });
        Check(Sql.RowField(Sql.Row(one, one, one, one, one, one, one, one, one, one, one, one, one, one, one, one, one, one, one, one, one, one)).Node is NestedRowNode { Items.Length: 22 });
        foreach (var family in Enum.GetValues<DatabaseFamily>())
        {
            var writer = new FixtureWriter(family);
            File.WriteAllLines(Path.Combine(directory, family + ".nested-atoms.sql"),
                [writer.Render(typedRow.Node), writer.Render(erased.Node), writer.Render(oneOnly.Node)]);
        }
        var element = SqlTypes.Text.Length(9);
        var array = element.Array();
        var nested = Sql.ArrayType(array.Type);
        Check(array.GetArrayComponentDataType() == element && array.GetArrayComponentType() == typeof(string)
            && array.GetArrayBaseDataType() == element.Descriptor && nested.GetArrayBaseDataType() == element.Descriptor
            && nested.GetArrayComponentType() == typeof(SqlArray<string>) && nested.GetArrayBaseType() == typeof(string)
            && element.GetArrayType() == typeof(SqlArray<string>) && element.GetArrayBaseType() == typeof(string)
            && element.GetArrayBaseDataType() == element.Descriptor && new SqlArrayType<SqlArray<string>,string>(array.Type, element).Type == array.Type);
        var conversion = StaticConversion<int,long>.Create("a01.numeric", SqlTypes.Int32, SqlTypes.Int64, v => checked((int)v), v => v);
        Check(conversion.GetFromType() == typeof(int) && conversion.GetToType() == typeof(long));
        Check(title.GetDataType() == Sql.GetDataType(title) && Sql.GetDataType<int>() == id.Type
            && title.GetCarrierType() == typeof(string) && id.Type.GetCarrierType() == typeof(int)
            && id.Type.GetFromType() == id.Type.GetToType());
        Check(SqlNullability.Unknown.Nullable() && !DataTypeOperations.NullabilityOf(false).Nullable()
            && DataTypeOperations.NullabilityOf(true) == SqlNullability.Nullable);
        Check(Sql.Type(name, element).DataType == element.Descriptor && Sql.Type("a.b").Name == Sql.Name("a.b")
            && Sql.Type("code", element).DataType == element.Descriptor && Sql.Type(name).DataType is null);
        var declared = Sql.PostgresType<int>(PostgresTypeFamily.Enum, Sql.Name("s", "colour"), "colour-codec", v => v);
        Check(declared.Type.IsEnum() && !SqlTypes.Int32.IsEnum() && SqlTypes.TupleId.IsRowId() && !SqlTypes.Int64.IsRowId());
        Check(!element.IsAssociativeArray() && !element.IsLob() && !element.IsNString() && !element.HasFixedLength()
            && !element.IsQualifiedRecord() && !element.IsRecord() && !element.IsUdt() && !element.IsUdtRecord()
            && !element.IsMultiset() && !element.IsOther() && !element.IsSpatial());
    }

    private static void Check(bool value, [System.Runtime.CompilerServices.CallerArgumentExpression(nameof(value))] string? fact = null)
    {
        if (!value) throw new InvalidOperationException(fact);
    }

    private static void Fails(string code, Action action)
    {
        try { action(); } catch (KordaOrmException e) when (e.Code == code) { return; }
        throw new InvalidOperationException("Expected " + code);
    }
}
