using System.Collections.Immutable;
using System.Text;
using System.Text.Json;
using Korda.Orm;

internal static class CollectionDecoderTests
{
    internal static void Run()
    {
        var normal = new NestedBudget(1_048_576, 10_000, 32);
        var shape = new NestedShapeDescriptor("nested.test.long", [new(0, "id", SqlTypes.Int64.Descriptor)],
            [new("id", 0, 1, ResultMemberKind.Scalar, SqlTypes.Int64.Descriptor)],
            [new(0, "id", ResultMemberKind.Scalar, SqlTypes.Int64.Descriptor)], NestedPresencePolicy.Required,
            normal, "test.long");
        ImmutableArray<long> Read(string data, NestedBudget? limit = null) => Decode(Encoding.UTF8.GetBytes(data), limit);
        ImmutableArray<long> Decode(byte[] bytes, NestedBudget? limit) =>
            NestedJsonDecoder.ReadCollection<long>(bytes, new(bytes, shape with {Budget = limit ?? normal},
                "parent.children", (limit ?? normal).MaxDepth), ReadLong);

        Program.Check(Read("[]  ", new(4, 0, 1)).IsEmpty, "Empty collection at the exact depth limit.");
        Program.Check(Read("[[1]]", new(5, 1, 2)).SequenceEqual([1L]), "Exact byte/item/depth thresholds.");
        Program.Check(Read("[[9007199254740993],[-9223372036854775808],[9223372036854775807],[9007199254740993]]")
            .SequenceEqual([9007199254740993L, long.MinValue, long.MaxValue, 9007199254740993L]), "Ordered Int64 duplicates.");
        foreach (var invalid in new[] {"", "null", "{}", "[1]", "[[null]]", "[[]]", "[[1,2]]", "[[1]][]",
            "[[1]", "[[\"wrong\"]]", "{\"$korda_error\":\"nested-budget\",\"extra\":true}"})
            Program.Reject("KORM-NESTED-003", () => Read(invalid));
        Program.Reject("KORM-NESTED-003", () => Decode([0x5b, 0xff, 0x5d], null));
        Program.Reject("KORM-NESTED-005", () => Read("[[1]]", new(4, 1, 2)));
        Program.Reject("KORM-NESTED-005", () => Read("[[1],[2]]", new(128, 1, 2)));
        Program.Reject("KORM-NESTED-005", () => Read("[[1]]", new(128, 1, 1)));
        const string sentinel = "{\"$korda_error\":\"nested-budget\"}";
        Program.Reject("KORM-NESTED-005", () => Read(sentinel));
        Program.Reject("KORM-NESTED-005", () => Read(sentinel + " \r\n"));
        Program.Reject("KORM-NESTED-003", () => Read(sentinel + "[]"));
        Program.Reject("KORM-NESTED-003", () => Read(sentinel + "!"));

        var embedded = Encoding.UTF8.GetBytes("[[" + sentinel + ",1]]");
        Program.Reject("KORM-NESTED-005", () => NestedJsonDecoder.ReadCollection<long>(embedded,
            new(embedded, shape, "parent", normal.MaxDepth), ReadChild));
        long ReadChild(ref Utf8JsonReader reader, NestedReadContext parent)
        {
            reader.Read();
            _ = NestedJsonDecoder.ReadCollectionValue<long>(ref reader, parent.Child(shape, "children"), ReadLong);
            throw new Exception("The embedded budget sentinel was accepted.");
        }

        var bytes = "[[1]]"u8.ToArray();
        Program.Reject("KORM-NESTED-003", () => NestedJsonDecoder.ReadCollection<long>(bytes,
            new(bytes.ToArray(), shape, "children", 32), ReadLong));
        Program.Reject("KORM-NESTED-003", () => NestedJsonDecoder.ReadCollection<long>(bytes,
            new(bytes, shape, "children", 32), static (ref Utf8JsonReader r, NestedReadContext _) => 1L));
    }

    private static long ReadLong(ref Utf8JsonReader r, NestedReadContext context)
    {
        if (!r.Read() || r.TokenType != JsonTokenType.Number || !r.TryGetInt64(out var id) ||
            !r.Read() || r.TokenType != JsonTokenType.EndArray)
            throw new FormatException(context.Path);
        return id;
    }
}
