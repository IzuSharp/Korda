using Korda.Orm;

internal static class DeclarationProfiles
{
    internal static void Verify(string directory)
    {
        var integer = SqlTypes.Int32;
        var number = SqlTypes.Decimal.Precision(8, 3);
        Check(integer.IsInteger() && integer.IsNumeric() && SqlTypes.UInt8.IsInteger() && SqlTypes.DecimalInteger.IsDecimal()
            && !integer.IsDecimal() && SqlTypes.Float64.IsFloat() && SqlTypes.Boolean.IsBoolean() && SqlTypes.Date.IsDate()
            && SqlTypes.Time.IsTime() && SqlTypes.Timestamp.IsTimestamp() && SqlTypes.OffsetTime.IsTimeWithTimeZone()
            && SqlTypes.TimestampTz.IsTimestampWithTimeZone() && SqlTypes.TimestampTz.IsDateTime()
            && SqlTypes.DayToSecond.IsInterval() && SqlTypes.DayToSecond.IsTemporal() && !integer.IsTemporal()
            && SqlTypes.Uuid.IsUuid() && SqlTypes.Binary.IsBinary() && SqlTypes.Text.IsString() && Sql.ArrayType(integer).Type.IsArray()
            && Sql.JsonType.IsJson() && Sql.JsonbType.IsJson() && Sql.Literal(SqlXml.ValueOf("<a/>")).Type.IsXml());
        Check(SqlTypes.Decimal.HasScale() && SqlTypes.Decimal.HasPrecision() && !integer.HasLength()
            && !integer.ScaleDefined() && !SqlTypes.Decimal.PrecisionDefined() && number.Precision() == 8
            && number.ScaleDefined() && number.Scale() == 3 && number.Scale(4).Scale() == 4
            && SqlTypes.Text.HasLength() && !SqlTypes.Text.LengthDefined() && SqlTypes.Text.Length(4).LengthDefined()
            && SqlTypes.NullableInt32.Nullable() && integer.Nullability() == SqlNullability.NonNull);
        var first = Sql.Literal(2).As("a");
        var second = Sql.Literal(8).As("b");
        var projected = Sql.Select(first, second).Projection;
        Check(projected.DataType("b") == integer.Descriptor && projected.DataType(1) == projected.DataType(Sql.Name("b"))
            && projected.DataTypes().SequenceEqual([integer.Descriptor, integer.Descriptor])
            && projected.Field("a") == first && projected.IndexOf(second) == 1 && projected.FieldsRow().Degree == 2
            && projected.FieldStream().SequenceEqual([first, second]) && Sql.Field(first) == first);
        Check(projected.Fields().SequenceEqual([first, second])
            && projected.Fields(1, 0, 1).SequenceEqual([second, first, second])
            && projected.Fields("b", "a").SequenceEqual([second, first])
            && projected.Fields(Sql.Name("b"), Sql.Name("a")).SequenceEqual([second, first])
            && projected.Fields(second, first).SequenceEqual([second, first])
            && SqlTypes.Text.Length(4).Length() == 4);
        var qualified = Sql.Name("first").Append("MiXeD").Append(Sql.Name("end"));
        Check(qualified.Qualified() && qualified.QualifierQualified() && qualified.Qualifier() == Sql.Name("first","MiXeD")
            && qualified.UnqualifiedName() == Sql.Name("end") && qualified.PartsCount() == 3
            && qualified.Parts().Select(part => part.Last()).SequenceEqual(qualified.Segments)
            && qualified.First() == "first" && qualified.EqualsIgnoreCase(Sql.QuotedName("FIRST","mixed","END")));
        var cteName = Sql.Name("t");
        var simple = Sql.Select(first, second);
        Check(cteName.As(simple).Node.Materialization == CteMaterialization.Default
            && cteName.AsMaterialized(simple).Node.Materialization == CteMaterialization.Materialized
            && cteName.AsNotMaterialized(simple).Node.Materialization == CteMaterialization.NotMaterialized
            && cteName.As().Node.Name == "t" && cteName.As(Sql.Window()).Node.Name == "t");
        string[] labels = Enumerable.Range(1,22).Select(i => "c" + i).ToArray();
        SqlName[] names = labels.Select(x => Sql.Name(x)).ToArray();
        IField[] fields = labels.Select(x => (IField)Sql.One().As(x)).ToArray();
        Check(cteName.Fields(labels).GetColumnNames().SequenceEqual(names));
        var row1 = Sql.Select(Sql.Project<Row<int>>(fields[..1]));
        Check(cteName.Fields(labels[0]).As(row1).Node.Columns.Columns.Length == 1);
        Check(cteName.Fields(names[0]).As(row1).Node.Columns.Columns[^1].Alias == labels[0]);
        var row2 = Sql.Select(Sql.Project<Row<int, int>>(fields[..2]));
        Check(cteName.Fields(labels[0], labels[1]).As(row2).Node.Columns.Columns.Length == 2);
        Check(cteName.Fields(names[0], names[1]).As(row2).Node.Columns.Columns[^1].Alias == labels[1]);
        var row3 = Sql.Select(Sql.Project<Row<int, int, int>>(fields[..3]));
        Check(cteName.Fields(labels[0], labels[1], labels[2]).As(row3).Node.Columns.Columns.Length == 3);
        Check(cteName.Fields(names[0], names[1], names[2]).As(row3).Node.Columns.Columns[^1].Alias == labels[2]);
        var row4 = Sql.Select(Sql.Project<Row<int, int, int, int>>(fields[..4]));
        Check(cteName.Fields(labels[0], labels[1], labels[2], labels[3]).As(row4).Node.Columns.Columns.Length == 4);
        Check(cteName.Fields(names[0], names[1], names[2], names[3]).As(row4).Node.Columns.Columns[^1].Alias == labels[3]);
        var row5 = Sql.Select(Sql.Project<Row<int, int, int, int, int>>(fields[..5]));
        Check(cteName.Fields(labels[0], labels[1], labels[2], labels[3], labels[4]).As(row5).Node.Columns.Columns.Length == 5);
        Check(cteName.Fields(names[0], names[1], names[2], names[3], names[4]).As(row5).Node.Columns.Columns[^1].Alias == labels[4]);
        var row6 = Sql.Select(Sql.Project<Row<int, int, int, int, int, int>>(fields[..6]));
        Check(cteName.Fields(labels[0], labels[1], labels[2], labels[3], labels[4], labels[5]).As(row6).Node.Columns.Columns.Length == 6);
        Check(cteName.Fields(names[0], names[1], names[2], names[3], names[4], names[5]).As(row6).Node.Columns.Columns[^1].Alias == labels[5]);
        var row7 = Sql.Select(Sql.Project<Row<int, int, int, int, int, int, int>>(fields[..7]));
        Check(cteName.Fields(labels[0], labels[1], labels[2], labels[3], labels[4], labels[5], labels[6]).As(row7).Node.Columns.Columns.Length == 7);
        Check(cteName.Fields(names[0], names[1], names[2], names[3], names[4], names[5], names[6]).As(row7).Node.Columns.Columns[^1].Alias == labels[6]);
        var row8 = Sql.Select(Sql.Project<Row<int, int, int, int, int, int, int, int>>(fields[..8]));
        Check(cteName.Fields(labels[0], labels[1], labels[2], labels[3], labels[4], labels[5], labels[6], labels[7]).As(row8).Node.Columns.Columns.Length == 8);
        Check(cteName.Fields(names[0], names[1], names[2], names[3], names[4], names[5], names[6], names[7]).As(row8).Node.Columns.Columns[^1].Alias == labels[7]);
        var row9 = Sql.Select(Sql.Project<Row<int, int, int, int, int, int, int, int, int>>(fields[..9]));
        Check(cteName.Fields(labels[0], labels[1], labels[2], labels[3], labels[4], labels[5], labels[6], labels[7], labels[8]).As(row9).Node.Columns.Columns.Length == 9);
        Check(cteName.Fields(names[0], names[1], names[2], names[3], names[4], names[5], names[6], names[7], names[8]).As(row9).Node.Columns.Columns[^1].Alias == labels[8]);
        var row10 = Sql.Select(Sql.Project<Row<int, int, int, int, int, int, int, int, int, int>>(fields[..10]));
        Check(cteName.Fields(labels[0], labels[1], labels[2], labels[3], labels[4], labels[5], labels[6], labels[7], labels[8], labels[9]).As(row10).Node.Columns.Columns.Length == 10);
        Check(cteName.Fields(names[0], names[1], names[2], names[3], names[4], names[5], names[6], names[7], names[8], names[9]).As(row10).Node.Columns.Columns[^1].Alias == labels[9]);
        var row11 = Sql.Select(Sql.Project<Row<int, int, int, int, int, int, int, int, int, int, int>>(fields[..11]));
        Check(cteName.Fields(labels[0], labels[1], labels[2], labels[3], labels[4], labels[5], labels[6], labels[7], labels[8], labels[9], labels[10]).As(row11).Node.Columns.Columns.Length == 11);
        Check(cteName.Fields(names[0], names[1], names[2], names[3], names[4], names[5], names[6], names[7], names[8], names[9], names[10]).As(row11).Node.Columns.Columns[^1].Alias == labels[10]);
        var row12 = Sql.Select(Sql.Project<Row<int, int, int, int, int, int, int, int, int, int, int, int>>(fields[..12]));
        Check(cteName.Fields(labels[0], labels[1], labels[2], labels[3], labels[4], labels[5], labels[6], labels[7], labels[8], labels[9], labels[10], labels[11]).As(row12).Node.Columns.Columns.Length == 12);
        Check(cteName.Fields(names[0], names[1], names[2], names[3], names[4], names[5], names[6], names[7], names[8], names[9], names[10], names[11]).As(row12).Node.Columns.Columns[^1].Alias == labels[11]);
        var row13 = Sql.Select(Sql.Project<Row<int, int, int, int, int, int, int, int, int, int, int, int, int>>(fields[..13]));
        Check(cteName.Fields(labels[0], labels[1], labels[2], labels[3], labels[4], labels[5], labels[6], labels[7], labels[8], labels[9], labels[10], labels[11], labels[12]).As(row13).Node.Columns.Columns.Length == 13);
        Check(cteName.Fields(names[0], names[1], names[2], names[3], names[4], names[5], names[6], names[7], names[8], names[9], names[10], names[11], names[12]).As(row13).Node.Columns.Columns[^1].Alias == labels[12]);
        var row14 = Sql.Select(Sql.Project<Row<int, int, int, int, int, int, int, int, int, int, int, int, int, int>>(fields[..14]));
        Check(cteName.Fields(labels[0], labels[1], labels[2], labels[3], labels[4], labels[5], labels[6], labels[7], labels[8], labels[9], labels[10], labels[11], labels[12], labels[13]).As(row14).Node.Columns.Columns.Length == 14);
        Check(cteName.Fields(names[0], names[1], names[2], names[3], names[4], names[5], names[6], names[7], names[8], names[9], names[10], names[11], names[12], names[13]).As(row14).Node.Columns.Columns[^1].Alias == labels[13]);
        var row15 = Sql.Select(Sql.Project<Row<int, int, int, int, int, int, int, int, int, int, int, int, int, int, int>>(fields[..15]));
        Check(cteName.Fields(labels[0], labels[1], labels[2], labels[3], labels[4], labels[5], labels[6], labels[7], labels[8], labels[9], labels[10], labels[11], labels[12], labels[13], labels[14]).As(row15).Node.Columns.Columns.Length == 15);
        Check(cteName.Fields(names[0], names[1], names[2], names[3], names[4], names[5], names[6], names[7], names[8], names[9], names[10], names[11], names[12], names[13], names[14]).As(row15).Node.Columns.Columns[^1].Alias == labels[14]);
        var row16 = Sql.Select(Sql.Project<Row<int, int, int, int, int, int, int, int, int, int, int, int, int, int, int, int>>(fields[..16]));
        Check(cteName.Fields(labels[0], labels[1], labels[2], labels[3], labels[4], labels[5], labels[6], labels[7], labels[8], labels[9], labels[10], labels[11], labels[12], labels[13], labels[14], labels[15]).As(row16).Node.Columns.Columns.Length == 16);
        Check(cteName.Fields(names[0], names[1], names[2], names[3], names[4], names[5], names[6], names[7], names[8], names[9], names[10], names[11], names[12], names[13], names[14], names[15]).As(row16).Node.Columns.Columns[^1].Alias == labels[15]);
        var row17 = Sql.Select(Sql.Project<Row<int, int, int, int, int, int, int, int, int, int, int, int, int, int, int, int, int>>(fields[..17]));
        Check(cteName.Fields(labels[0], labels[1], labels[2], labels[3], labels[4], labels[5], labels[6], labels[7], labels[8], labels[9], labels[10], labels[11], labels[12], labels[13], labels[14], labels[15], labels[16]).As(row17).Node.Columns.Columns.Length == 17);
        Check(cteName.Fields(names[0], names[1], names[2], names[3], names[4], names[5], names[6], names[7], names[8], names[9], names[10], names[11], names[12], names[13], names[14], names[15], names[16]).As(row17).Node.Columns.Columns[^1].Alias == labels[16]);
        var row18 = Sql.Select(Sql.Project<Row<int, int, int, int, int, int, int, int, int, int, int, int, int, int, int, int, int, int>>(fields[..18]));
        Check(cteName.Fields(labels[0], labels[1], labels[2], labels[3], labels[4], labels[5], labels[6], labels[7], labels[8], labels[9], labels[10], labels[11], labels[12], labels[13], labels[14], labels[15], labels[16], labels[17]).As(row18).Node.Columns.Columns.Length == 18);
        Check(cteName.Fields(names[0], names[1], names[2], names[3], names[4], names[5], names[6], names[7], names[8], names[9], names[10], names[11], names[12], names[13], names[14], names[15], names[16], names[17]).As(row18).Node.Columns.Columns[^1].Alias == labels[17]);
        var row19 = Sql.Select(Sql.Project<Row<int, int, int, int, int, int, int, int, int, int, int, int, int, int, int, int, int, int, int>>(fields[..19]));
        Check(cteName.Fields(labels[0], labels[1], labels[2], labels[3], labels[4], labels[5], labels[6], labels[7], labels[8], labels[9], labels[10], labels[11], labels[12], labels[13], labels[14], labels[15], labels[16], labels[17], labels[18]).As(row19).Node.Columns.Columns.Length == 19);
        Check(cteName.Fields(names[0], names[1], names[2], names[3], names[4], names[5], names[6], names[7], names[8], names[9], names[10], names[11], names[12], names[13], names[14], names[15], names[16], names[17], names[18]).As(row19).Node.Columns.Columns[^1].Alias == labels[18]);
        var row20 = Sql.Select(Sql.Project<Row<int, int, int, int, int, int, int, int, int, int, int, int, int, int, int, int, int, int, int, int>>(fields[..20]));
        Check(cteName.Fields(labels[0], labels[1], labels[2], labels[3], labels[4], labels[5], labels[6], labels[7], labels[8], labels[9], labels[10], labels[11], labels[12], labels[13], labels[14], labels[15], labels[16], labels[17], labels[18], labels[19]).As(row20).Node.Columns.Columns.Length == 20);
        Check(cteName.Fields(names[0], names[1], names[2], names[3], names[4], names[5], names[6], names[7], names[8], names[9], names[10], names[11], names[12], names[13], names[14], names[15], names[16], names[17], names[18], names[19]).As(row20).Node.Columns.Columns[^1].Alias == labels[19]);
        var row21 = Sql.Select(Sql.Project<Row<int, int, int, int, int, int, int, int, int, int, int, int, int, int, int, int, int, int, int, int, int>>(fields[..21]));
        Check(cteName.Fields(labels[0], labels[1], labels[2], labels[3], labels[4], labels[5], labels[6], labels[7], labels[8], labels[9], labels[10], labels[11], labels[12], labels[13], labels[14], labels[15], labels[16], labels[17], labels[18], labels[19], labels[20]).As(row21).Node.Columns.Columns.Length == 21);
        Check(cteName.Fields(names[0], names[1], names[2], names[3], names[4], names[5], names[6], names[7], names[8], names[9], names[10], names[11], names[12], names[13], names[14], names[15], names[16], names[17], names[18], names[19], names[20]).As(row21).Node.Columns.Columns[^1].Alias == labels[20]);
        var row22 = Sql.Select(Sql.Project<Row<int, int, int, int, int, int, int, int, int, int, int, int, int, int, int, int, int, int, int, int, int, int>>(fields[..22]));
        Check(cteName.Fields(labels[0], labels[1], labels[2], labels[3], labels[4], labels[5], labels[6], labels[7], labels[8], labels[9], labels[10], labels[11], labels[12], labels[13], labels[14], labels[15], labels[16], labels[17], labels[18], labels[19], labels[20], labels[21]).As(row22).Node.Columns.Columns.Length == 22);
        Check(cteName.Fields(names[0], names[1], names[2], names[3], names[4], names[5], names[6], names[7], names[8], names[9], names[10], names[11], names[12], names[13], names[14], names[15], names[16], names[17], names[18], names[19], names[20], names[21]).As(row22).Node.Columns.Columns[^1].Alias == labels[21]);
        var needle = Sql.Literal(2);
        var position = Sql.Field(needle, Sql.Literal(8), needle, needle);
        var single = Sql.Field(needle, new Field<int>[] { needle });
        var empty = Sql.Field(needle, Array.Empty<Field<int>>());
        var missing = Sql.Literal<int?>(null, SqlTypes.NullableInt32);
        var oneMissing = Sql.Field(missing,new[] { missing });
        var manyMissing = Sql.Field(missing,Sql.Literal<int?>(1,SqlTypes.NullableInt32),missing);
        Check(Sql.Field(first, 8, 2).Captured != ParameterValues.Empty);
        foreach (var family in Enum.GetValues<DatabaseFamily>())
        {
            var writer = new FixtureWriter(family);
            var collation = Sql.Collation(family switch { DatabaseFamily.PostgreSql => "C", DatabaseFamily.Sqlite => "BINARY", _ => "utf8mb4_bin" });
            if (family is DatabaseFamily.Sqlite or DatabaseFamily.PostgreSql)
            {
                var effectful = Sql.Fragment(writer.Profile, "probe()").AsField(SqlTypes.Int32);
                try
                {
                    writer.Render(Sql.Field(effectful, needle, needle).Node);
                    throw new InvalidOperationException("The field-position rewrite repeated an opaque input.");
                }
                catch (KordaOrmException e) when (e.Code == "KORM-DIALECT-001" && e.Operation == "field.position.repeat") { }
            }
            var unknownCollation = Sql.Literal("x").Collate(Sql.Collation("korda_missing_collation"));
            File.WriteAllText(Path.Combine(directory,family + ".unknown-collation.sql"),
                writer.Render(unknownCollation.Eq(Sql.Literal("x")).Node));
            File.WriteAllLines(Path.Combine(directory, family + ".declaration-profiles.sql"),
                [writer.Render(position.Node), writer.Render(single.Node), writer.Render(empty.Node),
                 writer.Render(oneMissing.Node), writer.Render(manyMissing.Node), writer.Render(Sql.Literal("ok").Collate(collation).Node),
                 writer.Render(Sql.Field(Sql.True()).Node)]);
        }
    }

    private static void Check(bool value, [System.Runtime.CompilerServices.CallerArgumentExpression(nameof(value))] string? fact = null)
    {
        if (!value) throw new InvalidOperationException(fact);
    }
}
