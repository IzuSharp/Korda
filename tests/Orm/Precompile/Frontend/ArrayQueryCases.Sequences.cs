using Korda.Orm;

internal static partial class ArrayQueryCases
{
    private static IEnumerable<ArrayCase> OptionCases() =>
    [
        Case(() => Sql.Select(Sql.Literal(Sql.Sequence<int>(Sql.Name("s")).WithOptions(cycle: true).Cycle))),
        Case(() => Sql.Select(Sql.Sequence<int>(Sql.Name("s")).WithOptions(start: Sql.Two(), min: Sql.One()).StartWith!)),
        Case(() => Sql.Select(Sql.Sequence<long>(Sql.Name("s")).WithOptions(cycle: true).NextVal()))
    ];

    private static IEnumerable<ArrayCase> EnumIndexCases() =>
    [
        Case(() => Sql.Select(Sql.Literal((int)Sql.EnumType(new[] { SortDirection.Descending, SortDirection.Ascending }, 2)!.Value))),
        Case(() => Sql.Select(Sql.Literal(Sql.EnumType<SortDirection>([SortDirection.Descending], 2).HasValue))),
        Case(() => Sql.Select(Sql.Literal(Sql.EnumType<SortDirection>([], 0) is null)))
    ];

    private static int SequenceSize => 2;
    private static IEnumerable<ArrayCase> CapturedSequenceCases() =>
    [
        Case(() => Sql.Sequence<int>(Sql.Name("s")).NextVals(SequenceSize))
    ];

    private static IEnumerable<ArrayCase> SequenceCases() =>
    [
        Case(() => Sql.Select(Sql.Literal(Sql.Sequence(Sql.Name("s")).Cache is null))),
        Case(() => Sql.Select(Sql.Literal(Sql.Sequence<int>(Sql.Name("s")).Cycle))),
        Case(() => Sql.Select(Sql.Literal(Sql.Sequence<short?>(Sql.Name("s")).StartWith is null))),
        Case(() => Sql.Select(Sql.Literal(Sql.Sequence(Sql.Name("s"), SqlTypes.NullableInt32).IncrementBy is null))),
        Case(() => Sql.Select(Sql.Literal(Sql.Sequence<long>(Sql.Name("s")).MaxValue is null))),
        Case(() => Sql.Select(Sql.Literal(Sql.Sequence(Sql.Name("s"), SqlTypes.Int16).MinValue is null))),
        Case(() => Sql.Select(Sql.Sequence<int>(Sql.Name("s")).CurrVal())),
        Case(() => Sql.Select(Sql.Sequence(Sql.Name("s"), SqlTypes.Int64).NextVal())),
        Case(() => Sql.Select(Sql.Sequence(Sql.Name("s"), SqlTypes.NullableInt64).CurrVal())),
        Case(() => Sql.Sequence<int>(Sql.Name("s")).NextVals(Sql.Two()))
    ];
}
