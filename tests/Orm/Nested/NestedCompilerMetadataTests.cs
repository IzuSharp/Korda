using System.Collections.Immutable;
using Korda.Orm;
using Nine = Korda.Orm.Row<int,int,int,int,int,int,int,int,int>;
using Full = Korda.Orm.Row<int,int,int,int,int,int,int,int,int,int,int,int,int,int,int,int,int,int,int,int,int,int>;

internal static class NestedCompilerMetadataTests
{
    internal static void Run()
    {
        CheckDegree<Nine>(9);
        CheckDegree<Full>(22);
        CheckDegree<Wide>(23);
        var a = Sql.Value(21, SqlTypes.Int32);
        var b = a.WithValue(34);
        var first = Nested.Row(Sql.Project<int>(a.As("value")));
        var second = Nested.Row(Sql.Project<int>(b.As("value")));
        Program.Check(((NestedRowNode)first.Node).Shape.Id == ((NestedRowNode)second.Node).Shape.Id &&
            first.Captured.GetCaptured(a.GetBoundParameter()).Value == 21 &&
            second.Captured.GetCaptured(b.GetBoundParameter()).Value == 34, "Shared shape, independent invocation values.");

        var source = Sql.Select(a.As("value"));
        var defaultBag = (NestedMultisetNode)Nested.Multiset(source).Node;
        var bounded = (NestedMultisetNode)Nested.Multiset(source, new(128,2,4)).Node;
        Program.Check(defaultBag.Shape.Id != bounded.Shape.Id && bounded.Shape.Budget == new NestedBudget(128,2,4),
            "Structural budgets distinguish mapping shapes.");
        Program.Reject("KORM-NESTED-004", () => Nested.Collect(source));
        var same = (NestedMultisetNode)Sql.Multiset(source, budget: new(128,2,4)).Node;
        Program.Check(same.Shape.Id == bounded.Shape.Id && same.Query == bounded.Query && !same.Ordered,
            "Nested adapter preserves the shared language recipe.");
    }

    private static void CheckDegree<T>(int degree)
    {
        var table = Table.Define(Sql.Name("wide"));
        IField[] fields = [.. Enumerable.Range(0, degree).Select(i => table.Column("f" + i, SqlTypes.Int32))];
        var projection = Sql.Project<T>(fields);
        var correct = (NestedRowNode)Sql.RowAsField(projection).Node;
        var field = Nested.Row(projection);
        var nested = (NestedRowNode)field.Node;
        Program.Check(nested.Shape.Id == correct.Shape.Id && nested.Shape.MappingId == ClrTypeIdentity.FromRuntime(typeof(T)).CanonicalName,
            "Portable mapping identity for row degree " + degree);
        var pg = new SqlProfile(DatabaseFamily.PostgreSql,new(18,0),new(19,0),PlaceholderStyle.Numbered,
            ImmutableDictionary<string,string>.Empty);
        var lowered = (SelectNode)NestedLowering.Lower(Sql.Select(field.As("wide")).From(table).Node,pg);
        var shape = lowered.NestedResult!;
        Program.Check(shape.Columns.Length == degree && shape.Members.Single().Width == degree &&
            shape.Members[0].Nested!.JsonMembers.Select(c => c.CellIndex).SequenceEqual(Enumerable.Range(0,degree)),
            "Physical and JSON degrees for " + degree);
    }

    private sealed record Wide(int F0,int F1,int F2,int F3,int F4,int F5,int F6,int F7,int F8,int F9,int F10,int F11,
        int F12,int F13,int F14,int F15,int F16,int F17,int F18,int F19,int F20,int F21,int F22);
}
