using System.Collections.Immutable;
using System.Text;
using System.Text.Json;
using Korda.Orm;

internal static class BudgetTests
{
    internal static void Run()
    {
        NestedShapeDescriptor Longs(int items) => new("nested.longs", [new(0,"id",SqlTypes.Int64.Descriptor)],
            [new("id",0,1,ResultMemberKind.Scalar,SqlTypes.Int64.Descriptor)],
            [new(0,"id",ResultMemberKind.Scalar,SqlTypes.Int64.Descriptor)], NestedPresencePolicy.Required,
            new(512,items,8), "test.long");
        ImmutableArray<ImmutableArray<long>> Decode(string json, NestedShapeDescriptor child)
        {
            var outer = new NestedShapeDescriptor("nested.groups", [new(0,"values",SqlTypes.Text.Descriptor)],
                [new("values",0,1,ResultMemberKind.Collection,SqlTypes.Text.Descriptor,child)],
                [new(0,"values",ResultMemberKind.Collection,SqlTypes.Text.Descriptor,child)], NestedPresencePolicy.Required,
                new(512,4,8), "test.groups");
            byte[] data = Encoding.UTF8.GetBytes(json);
            return NestedJsonDecoder.ReadCollection<ImmutableArray<long>>(data,new(data,outer,"groups",8),ReadGroup);
        }
        var result = Decode("[[[[9],[9]]],[[]]]", Longs(2));
        Program.Check(result.Length == 2 && result[0].SequenceEqual([9L,9L]) && result[1].IsEmpty, "Recursive collection multiplicities.");
        Program.Reject("KORM-NESTED-005", () => Decode("[[[[1],[2]]]]", Longs(1)));
        Program.Reject("KORM-NESTED-003", () => Decode("[[[[1],{}]]]", Longs(2)));
        Program.Reject("KORM-NESTED-005", () => Decode("[[{\"$korda_error\":\"nested-budget\"}]]", Longs(2)));
        var shape = Longs(2);
        var remaining = new NestedReadContext(default, shape, "outer", 1);
        Program.Reject("KORM-NESTED-005", () => remaining.Child(shape, "inner"));
        foreach (var bad in new Action[] {
            () => new NestedOptions(maxBytes:1), () => new NestedOptions(maxBytes:1048577), () => new NestedOptions(maxItems:-1),
            () => new NestedOptions(maxItems:10001), () => new NestedOptions(maxDepth:0), () => new NestedOptions(maxDepth:33) })
        {
            try { bad(); } catch (ArgumentOutOfRangeException ex) when (Equals(ex.Data["KordaCode"], "KORM-NESTED-005")) { continue; }
            throw new InvalidOperationException("Invalid nested budget was accepted.");
        }
    }

    private static ImmutableArray<long> ReadGroup(ref Utf8JsonReader r, NestedReadContext c)
    {
        if (!r.Read()) throw new FormatException();
        var member = c.Shape.JsonMembers[0];
        var result = NestedJsonDecoder.ReadCollectionValue<long>(ref r,c.Child(member.Nested!,member.Name),ReadLong);
        if (!r.Read() || r.TokenType != JsonTokenType.EndArray) throw new FormatException();
        return result;
    }

    private static long ReadLong(ref Utf8JsonReader r, NestedReadContext c)
    {
        if (!r.Read()) throw new FormatException();
        long value = NestedJsonCells.Int64(ref r,c);
        if (!r.Read() || r.TokenType != JsonTokenType.EndArray) throw new FormatException();
        return value;
    }
}
