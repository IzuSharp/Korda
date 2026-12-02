using System.Collections.Immutable;
using System.Text;
using Korda.Orm;

internal static class DynamicRecordTests
{
    internal static void Run()
    {
        var integer = SqlTypes.NullableInt32;
        var document = Sql.GetDataType<JsonText?>();
        var binary = SqlTypes.Binary;
        var shape = Shape(("count", integer.Descriptor, "cast.int32.checked"), ("doc", document.Descriptor, null), ("payload", binary.Descriptor, null));
        var profile = new SqlProfile(DatabaseFamily.PostgreSql, new(18, 0), new(19, 0), PlaceholderStyle.Numbered,
            ImmutableDictionary<string, string>.Empty);
        ImmutableArray<DynamicRecord> Decode(NestedShapeDescriptor layout, string json)
        {
            NestedDynamicRecords.Validate(layout, profile);
            var bytes = Encoding.UTF8.GetBytes(json);
            return NestedJsonDecoder.ReadCollection<DynamicRecord>(bytes, new(bytes, layout, "root.items", layout.Budget.MaxDepth), NestedDynamicRecords.Read);
        }

        var records = Decode(shape, """[[3,[1,null],"A2FF"],[null,[0,null],""]]""");
        Program.Check(records.Length == 2 && records[0].Get("count", integer) == 3 && records[1].Get(0, integer) == null,
            "Variable records must preserve nullable integer carriers and physical order.");
        Program.Check(records[0].Shape.Columns[0].ConversionId == "cast.int32.checked" &&
            records[0].Get("doc", document)!.Value.ToString() == "null" && records[1].Get("doc", document) == null,
            "SQL NULL and JSON null must remain different cells with their original descriptors.");
        Program.Check(records[0].Get("payload", binary).SequenceEqual(new byte[] { 0xa2, 0xff }) &&
            records[1].Get("payload", binary).Length == 0, "Binary cells must own the decoded bytes.");
        var documentToken = ((DynamicCell<JsonText?>)records[0].Cells[1]).CaptureToken();
        Program.Check(documentToken.Value!.Value.ToString() == "null", "A decoded JSON cell must retain its parameter snapshot policy.");
        var binaryToken = ((DynamicCell<byte[]>)records[0].Cells[2]).CaptureToken();
        records[0].Get("payload", binary)[0] = 0;
        Program.Check(binaryToken.Value[0] == 0xa2, "Binding a dynamic binary cell must copy its bytes.");
        var renamed = shape with { RowColumns = shape.RowColumns.SetItem(0, shape.RowColumns[0] with { Alias = "physical_count" }) };
        var named = Decode(renamed, """[[7,[0,null],""]]""").Single();
        Program.Check(named.Get("physical_count", integer) == 7 && named.GetMember("count", integer) == 7,
            "A logical name may differ from its physical column alias.");
        Program.Reject("KORM-MAP-002", () => records[0].Get(0, SqlTypes.Int32));
        Program.Reject("KORM-NESTED-003", () => Decode(shape, """[[3,[0,null]]]"""));
        Program.Reject("KORM-NESTED-003", () => Decode(shape, """[[3,[0,null],"",1]]"""));
        Program.Reject("KORM-NESTED-003", () => Decode(shape, """[[3,[0,null],null]]"""));
        Program.Reject("KORM-NESTED-005", () => Decode(shape with { Budget = new(1024, 0, 8) }, """[[3,[0,null],""]]"""));
        try
        {
            Decode(shape, """[[2147483648,[0,null],""]]""");
            throw new InvalidOperationException("An out-of-range checked integer passed its dynamic reader.");
        }
        catch (KordaOrmException e) when (e.Code == "KORM-TYPE-005" && e.ExpressionPath == "root.items.count") { }
        var wrong = shape with { JsonMembers = shape.JsonMembers.SetItem(0, shape.JsonMembers[0] with { Name = "other" }) };
        Program.Reject("KORM-MAP-002", () => Decode(wrong, "[]"));
        var unsupported = Shape(("count", integer.Descriptor, "other.reader"));
        Program.Reject("KORM-NESTED-006", () => Decode(unsupported, "[]"));
    }

    private static NestedShapeDescriptor Shape(params (string Name, SqlTypeDescriptor Type, string? Conversion)[] fields)
    {
        var columns = fields.Select((f, i) => new ResultColumn(i, f.Name, f.Type, f.Conversion)).ToImmutableArray();
        var flat = ResultShape.Flat(columns);
        var cells = fields.Select((f, i) => new NestedJsonMember(i, f.Name, ResultMemberKind.Scalar, f.Type, ConversionId: f.Conversion)).ToImmutableArray();
        return new("variable-record", columns, flat.Members, cells, NestedPresencePolicy.Required, new(4096, 64, 16),
            ClrTypeIdentity.FromRuntime(typeof(DynamicRecord)).CanonicalName);
    }
}
