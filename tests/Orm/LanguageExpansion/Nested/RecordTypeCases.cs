using Korda.Orm;

internal static class RecordTypeCases
{
    internal static void Run()
    {
        var a = Table.Define(Sql.Name("s","author"));
        var b = Table.Define(Sql.Name("s","book"));
        var aid = a.Column("id",SqlTypes.Int32);
        var bid = b.Column("id",SqlTypes.Int32);
        var title = b.Column("title",SqlTypes.Text,"book.title");
        IField[] input = [aid,bid,title];
        var row = Sql.RecordType(input);
        input[0] = title;
        if (row.Fields.Length != 3 || row.Fields[0] != aid || row.Field<int>("id") != aid ||
            row.Field<int>(Sql.Name("s","book","id")) != bid || row.Field<int>(Sql.Name("other","id")) != aid ||
            row.Field<string>(2) != title || row.Field<int>(100) != null || row.Field<int>("missing") != null ||
            row.Type(-1) != null || row.Type("title") != typeof(string) || row.Type(Sql.Name("s","author","id")) != typeof(int) ||
            row.FieldsIncludingHidden() != row || !row.Types().SequenceEqual([typeof(int),typeof(int),typeof(string)]))
            throw new Exception("The record type must retain duplicate field order and exact qualified match precedence.");
        var alias = b.As("b");
        var aliased = alias.Column("id",SqlTypes.Int32);
        var derived = Sql.Select(bid).From(b).AsTable("d");
        var projected = derived.Column("id",SqlTypes.Int32);
        var qualified = Sql.RecordType(aid,aliased,projected);
        if (qualified.Field<int>(Sql.Name("b","id")) != aliased || qualified.Field<int>(Sql.Name("d","id")) != projected ||
            qualified.Field<int>(Sql.Name("other","d","id")) != projected || ((IFieldPayload)aliased).PhysicalColumnOwner is not null ||
            ((IFieldPayload)aliased).ColumnSource != alias || ((IFieldPayload)projected).ColumnSource != derived)
            throw new Exception("Aliased and projected columns must keep their own qualifiers and relation handles.");
        try { row.Type("missing"); throw new Exception("Unknown named fields must fail a type lookup."); }
        catch (KordaOrmException error) when (error.Code == "KORM-MAP-002") { }
        var empty = Sql.RecordType(Array.Empty<IField>());
        if (empty.Fields.Length != 0) throw new Exception("An empty record type has no fields.");
        var calls = 0;
        IEnumerable<IField> Once()
        {
            if (++calls != 1) throw new Exception("Metadata list enumerated twice.");
            yield return title;
        }
        if (Sql.RecordType(Once()).Fields.Single() != title || calls != 1) throw new Exception("Record type enumeration.");
        var seq = Sql.Sequence<long>(Sql.Name("s","seq"));
        if (seq.Type != SqlTypes.Int64) throw new Exception("Sequence type inference changed the closed carrier.");
        Degrees(aid);
    }
    private static void Degrees(Field<int> f)
    {
        SqlRecordType<Row<int>> row1 = Sql.RecordType(f);
        if (row1.Fields.Length != 1) throw new Exception("Degree 1");
        SqlRecordType<Row<int,int>> row2 = Sql.RecordType(f,f);
        if (row2.Fields.Length != 2) throw new Exception("Degree 2");
        SqlRecordType<Row<int,int,int>> row3 = Sql.RecordType(f,f,f);
        if (row3.Fields.Length != 3) throw new Exception("Degree 3");
        SqlRecordType<Row<int,int,int,int>> row4 = Sql.RecordType(f,f,f,f);
        if (row4.Fields.Length != 4) throw new Exception("Degree 4");
        SqlRecordType<Row<int,int,int,int,int>> row5 = Sql.RecordType(f,f,f,f,f);
        if (row5.Fields.Length != 5) throw new Exception("Degree 5");
        SqlRecordType<Row<int,int,int,int,int,int>> row6 = Sql.RecordType(f,f,f,f,f,f);
        if (row6.Fields.Length != 6) throw new Exception("Degree 6");
        SqlRecordType<Row<int,int,int,int,int,int,int>> row7 = Sql.RecordType(f,f,f,f,f,f,f);
        if (row7.Fields.Length != 7) throw new Exception("Degree 7");
        SqlRecordType<Row<int,int,int,int,int,int,int,int>> row8 = Sql.RecordType(f,f,f,f,f,f,f,f);
        if (row8.Fields.Length != 8) throw new Exception("Degree 8");
        SqlRecordType<Row<int,int,int,int,int,int,int,int,int>> row9 = Sql.RecordType(f,f,f,f,f,f,f,f,f);
        if (row9.Fields.Length != 9) throw new Exception("Degree 9");
        SqlRecordType<Row<int,int,int,int,int,int,int,int,int,int>> row10 = Sql.RecordType(f,f,f,f,f,f,f,f,f,f);
        if (row10.Fields.Length != 10) throw new Exception("Degree 10");
        SqlRecordType<Row<int,int,int,int,int,int,int,int,int,int,int>> row11 = Sql.RecordType(f,f,f,f,f,f,f,f,f,f,f);
        if (row11.Fields.Length != 11) throw new Exception("Degree 11");
        SqlRecordType<Row<int,int,int,int,int,int,int,int,int,int,int,int>> row12 = Sql.RecordType(f,f,f,f,f,f,f,f,f,f,f,f);
        if (row12.Fields.Length != 12) throw new Exception("Degree 12");
        SqlRecordType<Row<int,int,int,int,int,int,int,int,int,int,int,int,int>> row13 = Sql.RecordType(f,f,f,f,f,f,f,f,f,f,f,f,f);
        if (row13.Fields.Length != 13) throw new Exception("Degree 13");
        SqlRecordType<Row<int,int,int,int,int,int,int,int,int,int,int,int,int,int>> row14 = Sql.RecordType(f,f,f,f,f,f,f,f,f,f,f,f,f,f);
        if (row14.Fields.Length != 14) throw new Exception("Degree 14");
        SqlRecordType<Row<int,int,int,int,int,int,int,int,int,int,int,int,int,int,int>> row15 = Sql.RecordType(f,f,f,f,f,f,f,f,f,f,f,f,f,f,f);
        if (row15.Fields.Length != 15) throw new Exception("Degree 15");
        SqlRecordType<Row<int,int,int,int,int,int,int,int,int,int,int,int,int,int,int,int>> row16 = Sql.RecordType(f,f,f,f,f,f,f,f,f,f,f,f,f,f,f,f);
        if (row16.Fields.Length != 16) throw new Exception("Degree 16");
        SqlRecordType<Row<int,int,int,int,int,int,int,int,int,int,int,int,int,int,int,int,int>> row17 = Sql.RecordType(f,f,f,f,f,f,f,f,f,f,f,f,f,f,f,f,f);
        if (row17.Fields.Length != 17) throw new Exception("Degree 17");
        SqlRecordType<Row<int,int,int,int,int,int,int,int,int,int,int,int,int,int,int,int,int,int>> row18 = Sql.RecordType(f,f,f,f,f,f,f,f,f,f,f,f,f,f,f,f,f,f);
        if (row18.Fields.Length != 18) throw new Exception("Degree 18");
        SqlRecordType<Row<int,int,int,int,int,int,int,int,int,int,int,int,int,int,int,int,int,int,int>> row19 = Sql.RecordType(f,f,f,f,f,f,f,f,f,f,f,f,f,f,f,f,f,f,f);
        if (row19.Fields.Length != 19) throw new Exception("Degree 19");
        SqlRecordType<Row<int,int,int,int,int,int,int,int,int,int,int,int,int,int,int,int,int,int,int,int>> row20 = Sql.RecordType(f,f,f,f,f,f,f,f,f,f,f,f,f,f,f,f,f,f,f,f);
        if (row20.Fields.Length != 20) throw new Exception("Degree 20");
        SqlRecordType<Row<int,int,int,int,int,int,int,int,int,int,int,int,int,int,int,int,int,int,int,int,int>> row21 = Sql.RecordType(f,f,f,f,f,f,f,f,f,f,f,f,f,f,f,f,f,f,f,f,f);
        if (row21.Fields.Length != 21) throw new Exception("Degree 21");
        SqlRecordType<Row<int,int,int,int,int,int,int,int,int,int,int,int,int,int,int,int,int,int,int,int,int,int>> row22 = Sql.RecordType(f,f,f,f,f,f,f,f,f,f,f,f,f,f,f,f,f,f,f,f,f,f);
        if (row22.Fields.Length != 22) throw new Exception("Degree 22");
    }
}
