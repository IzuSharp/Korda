using Korda.Orm;

internal static partial class WindowQueryCases
{
    private static Fixture[] CapturedFixtures() =>
    [
        Case(() => Sql.Select(Sql.Lag(fallback: 4, offset: Sql.Value(1), value: Sql.Value(7)).Over(Sql.Window().OrderBy(Sql.One().Asc())))),
        Case(() => Sql.Select(Sql.Lag(offset: 1, value: Sql.Value(7)).Over(Sql.Window().OrderBy(Sql.One().Asc())))),
        Case(() => Sql.Select(Sql.Lag(fallback: 4, offset: 1, value: Sql.Value(7)).Over(Sql.Window().OrderBy(Sql.One().Asc())))),
        Case(() => Sql.Select(Sql.Lag(fallback: Sql.Value(4), offset: 1, value: Sql.Value(7)).Over(Sql.Window().OrderBy(Sql.One().Asc())))),
        Case(() => Sql.Select(Sql.Lag(fallback: (int?)4, offset: Sql.Value(1), value: Sql.Value((int?)7)).Over(Sql.Window().OrderBy(Sql.One().Asc())))),
        Case(() => Sql.Select(Sql.Lag(offset: 1, value: Sql.Value((int?)7)).Over(Sql.Window().OrderBy(Sql.One().Asc())))),
        Case(() => Sql.Select(Sql.Lag(fallback: Sql.Value((int?)4), offset: 1, value: Sql.Value((int?)7)).Over(Sql.Window().OrderBy(Sql.One().Asc())))),
        Case(() => Sql.Select(Sql.Lag(fallback: (int?)4, offset: 1, value: Sql.Value((int?)7)).Over(Sql.Window().OrderBy(Sql.One().Asc())))),
        Case(() => Sql.Select(Sql.LagReference(fallback: "fallback", offset: Sql.Value(1), value: Sql.Literal("s")).Over(Sql.Window().OrderBy(Sql.One().Asc())))),
        Case(() => Sql.Select(Sql.LagReference(offset: 1, value: Sql.Literal("s")).Over(Sql.Window().OrderBy(Sql.One().Asc())))),
        Case(() => Sql.Select(Sql.LagReference(fallback: "fallback", offset: 1, value: Sql.Literal("s")).Over(Sql.Window().OrderBy(Sql.One().Asc())))),
        Case(() => Sql.Select(Sql.LagReference(fallback: Sql.Literal("f"), offset: 1, value: Sql.Literal("s")).Over(Sql.Window().OrderBy(Sql.One().Asc())))),
        Case(() => Sql.Select(Sql.Lead(fallback: 4, offset: Sql.Value(1), value: Sql.Value(7)).Over(Sql.Window().OrderBy(Sql.One().Asc())))),
        Case(() => Sql.Select(Sql.Lead(offset: 1, value: Sql.Value(7)).Over(Sql.Window().OrderBy(Sql.One().Asc())))),
        Case(() => Sql.Select(Sql.Lead(fallback: 4, offset: 1, value: Sql.Value(7)).Over(Sql.Window().OrderBy(Sql.One().Asc())))),
        Case(() => Sql.Select(Sql.Lead(fallback: Sql.Value(4), offset: 1, value: Sql.Value(7)).Over(Sql.Window().OrderBy(Sql.One().Asc())))),
        Case(() => Sql.Select(Sql.Lead(fallback: (int?)4, offset: Sql.Value(1), value: Sql.Value((int?)7)).Over(Sql.Window().OrderBy(Sql.One().Asc())))),
        Case(() => Sql.Select(Sql.Lead(offset: 1, value: Sql.Value((int?)7)).Over(Sql.Window().OrderBy(Sql.One().Asc())))),
        Case(() => Sql.Select(Sql.Lead(fallback: Sql.Value((int?)4), offset: 1, value: Sql.Value((int?)7)).Over(Sql.Window().OrderBy(Sql.One().Asc())))),
        Case(() => Sql.Select(Sql.Lead(fallback: (int?)4, offset: 1, value: Sql.Value((int?)7)).Over(Sql.Window().OrderBy(Sql.One().Asc())))),
        Case(() => Sql.Select(Sql.LeadReference(fallback: "fallback", offset: Sql.Value(1), value: Sql.Literal("s")).Over(Sql.Window().OrderBy(Sql.One().Asc())))),
        Case(() => Sql.Select(Sql.LeadReference(offset: 1, value: Sql.Literal("s")).Over(Sql.Window().OrderBy(Sql.One().Asc())))),
        Case(() => Sql.Select(Sql.LeadReference(fallback: "fallback", offset: 1, value: Sql.Literal("s")).Over(Sql.Window().OrderBy(Sql.One().Asc())))),
        Case(() => Sql.Select(Sql.LeadReference(fallback: Sql.Literal("f"), offset: 1, value: Sql.Literal("s")).Over(Sql.Window().OrderBy(Sql.One().Asc())))),
        Case(() => Sql.Select(Sql.NthValue(offset: 1, value: Sql.Value(7)).Over(Sql.Window().OrderBy(Sql.One().Asc())))),
        Case(() => Sql.Select(Sql.NthValue(offset: 1, value: Sql.Value((int?)7)).Over(Sql.Window().OrderBy(Sql.One().Asc())))),
        Case(() => Sql.Select(Sql.NthValueReference(offset: 1, value: Sql.Literal("s")).Over(Sql.Window().OrderBy(Sql.One().Asc())))),
        Case(() => Sql.Select(Sql.Ntile(buckets: 3).Over(Sql.Window().OrderBy(Sql.One().Asc())))),
        Case(() => Sql.Select(Sql.RatioToReport(value: 3).Over(Sql.Window().OrderBy(Sql.One().Asc())))),
        Case(() => Sql.Select(Sql.Lag(Sql.Value((short?)3), 1, (short?)null).Over())),
        Case(() => Sql.Select(Sql.Lead(Sql.Value((long)3), 1, 9L).Over(Sql.Window()))),
        Case(() => Sql.Select(Sql.RatioToReport(3.5m).Over(Sql.Window().OrderBy(Sql.Two().Desc())))),
        Case(() => Sql.Select(Sql.LagReference(Sql.Literal<string?>("s"), 1, (string?)null).Over())),
    ];
}
