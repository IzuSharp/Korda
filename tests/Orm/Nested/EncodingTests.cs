using System.Text;
using System.Text.Json;
using Korda.Orm;

internal static class EncodingTests
{
    private static readonly NestedBudget Limits = new(4096, 16, 12);
    private static readonly NestedShapeDescriptor Shape = new("test.scalar",
        [new(0, "cell", SqlTypes.Text.Descriptor)], [new("cell", 0, 1, ResultMemberKind.Scalar, SqlTypes.Text.Descriptor)],
        [new(0, "cell", ResultMemberKind.Scalar, SqlTypes.Text.Descriptor)], NestedPresencePolicy.Required, Limits, "test.scalar");

    private static T Decode<T>(string json, NestedElementReader<T> cell)
    {
        byte[] payload = Encoding.UTF8.GetBytes("[[" + json + "]]");
        return NestedJsonDecoder.ReadCollection<T>(payload, new(payload, Shape, "items.cell", Limits.MaxDepth), Read)[0];
        T Read(ref Utf8JsonReader r, NestedReadContext c)
        {
            if (!r.Read()) throw new FormatException();
            T value = cell(ref r, c);
            if (!r.Read() || r.TokenType != JsonTokenType.EndArray) throw new FormatException();
            return value;
        }
    }

    internal static void Run()
    {
        Program.Check(Decode("true", NestedJsonCells.Boolean), "Boolean tokens.");
        Program.Reject("KORM-NESTED-003", () => Decode("2", NestedJsonCells.Boolean));
        Program.Check(Decode("\"猫\\u0000😃\"", NestedJsonCells.Text) == "猫\0😃", "UTF-8 and embedded NUL.");
        Program.Check(Decode("456", CheckedInt) == 456, "Checked Int32 conversion.");
        Program.Reject("KORM-TYPE-005", () => Decode("2147483648", CheckedInt));
        Program.Reject("KORM-NESTED-003", () => Decode("\"456\"", CheckedInt));
        Program.Reject("KORM-TYPE-005", () => Decode("1e999", Double));
        Program.Check(Decode("\"79228162514264337593543950335\"", Decimal) == decimal.MaxValue, "Decimal exact upper bound.");
        Program.Reject("KORM-TYPE-005", () => Decode("\"1.00000000000000000000000000001\"", Decimal));
        Program.Reject("KORM-TYPE-005", () => Decode("\"1e3\"", Decimal));
        Program.Check(Decode("\"001.2300\"", FixedDecimal) == 1.23m, "Trailing zeroes and SQL facets.");
        Program.Reject("KORM-NESTED-003", () => Decode("\"123.01\"", FixedDecimal));
        Program.Reject("KORM-NESTED-003", () => Decode("\"1.234\"", FixedDecimal));
        Program.Check(Decode("\"ABCDEF01\"", NestedJsonCells.Binary).SequenceEqual(new byte[] { 0xab, 0xcd, 0xef, 1 }), "Owned binary.");
        Program.Reject("KORM-NESTED-003", () => Decode("\"abcd\"", NestedJsonCells.Binary));
        Program.Check(Decode("\"2024-02-29\"", NestedJsonCells.Date) == new DateOnly(2024,2,29), "ISO leap day.");
        Program.Check(Decode("\"2024-02-29T20:01:02.123000Z\"", Instant).Offset == TimeSpan.Zero, "UTC instant.");
        Program.Reject("KORM-NESTED-003", () => Decode("\"2024-02-29T20:01:02.123001Z\"", Instant));
        Program.Check(Decode("[0,null]", Json) is null, "SQL NULL.");
        Program.Check(Decode("[1,null]", Json)!.Value.ToString() == "null", "JSON null.");
        Program.Check(Decode("[1,\"null\"]", Json)!.Value.ToString() == "\"null\"", "JSON string null.");
        Program.Check(Decode("[1,{\"present\":null}]", Json)!.Value.ToString() == "{\"present\":null}", "Missing properties are not synthesized.");
        Program.Reject("KORM-NESTED-003", () => Decode("[0,{}]", Json));
        Program.Reject("KORM-NESTED-003", () => Decode("[1,null,3]", Json));
        Program.Reject("KORM-NESTED-003", () => Decode("[0,null]", RequiredJson));

        var deepJson = "[1," + new string('[', 12) + "0" + new string(']', 12) + "]";
        Program.Reject("KORM-NESTED-005", () => Decode(deepJson, Json));
        static int CheckedInt(ref Utf8JsonReader r, NestedReadContext c) => NestedJsonCells.Int32(ref r,c,"cast.int32.checked");
        static double Double(ref Utf8JsonReader r, NestedReadContext c) => NestedJsonCells.Double(ref r,c,"aggregate.floating.double");
        static decimal Decimal(ref Utf8JsonReader r, NestedReadContext c) => NestedJsonCells.Decimal(ref r,c,new(),"aggregate.numeric-avg.decimal");
        static decimal FixedDecimal(ref Utf8JsonReader r, NestedReadContext c) => NestedJsonCells.Decimal(ref r,c,new(Precision:4, Scale:2));
        static DateTimeOffset Instant(ref Utf8JsonReader r, NestedReadContext c) => NestedJsonCells.Instant(ref r,c,3);
        static JsonText? Json(ref Utf8JsonReader r, NestedReadContext c) => NestedJsonCells.Json(ref r,c,true);
        static JsonText? RequiredJson(ref Utf8JsonReader r, NestedReadContext c) => NestedJsonCells.Json(ref r,c,false);
    }
}
