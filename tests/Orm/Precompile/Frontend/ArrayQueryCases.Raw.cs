using Korda.Orm;

internal static partial class ArrayQueryCases
{
    private static SqlArray<int> RuntimeArray => SqlArray<int>.Create(SqlTypes.Int32, [1, 2]);
    private static int RuntimeElement => 2;
    private static string RuntimeText => "o";

    private static IEnumerable<ArrayCase> RawCases() =>
    [
        Case(() => Sql.Select(Sql.One()).Where(Sql.ArrayAllMatch(Integers, RuntimeArray, Sql.Lambda("v", SqlTypes.Int32, v => v.Eq(Sql.One()))))),
        Case(() => Sql.Select(Sql.One()).Where(Sql.ArrayAllMatch(Integers, RuntimeArray, v => v.Eq(Sql.One())))),
        Case(() => Sql.Select(Sql.One()).Where(Sql.ArrayAnyMatch(Integers, RuntimeArray, Sql.Lambda("v", SqlTypes.Int32, v => v.Eq(Sql.One()))))),
        Case(() => Sql.Select(Sql.One()).Where(Sql.ArrayAnyMatch(Integers, RuntimeArray, v => v.Eq(Sql.One())))),
        Case(() => Sql.Select(Sql.Cardinality(Integers, Sql.ArrayAppend(Integers, RuntimeArray, RuntimeElement)))),
        Case(() => Sql.Select(Sql.Cardinality(Integers, Sql.ArrayAppend(Integers, RuntimeArray, Sql.One())))),
        Case(() => Sql.Select(Sql.Cardinality(Integers, Sql.ArrayAppend(Integers, Numbers, RuntimeElement)))),
        Case(() => Sql.Select(Sql.Cardinality(Integers, Sql.ArrayCat(Integers, RuntimeArray, RuntimeArray)))),
        Case(() => Sql.Select(Sql.Cardinality(Integers, Sql.ArrayCat(Integers, RuntimeArray, Numbers)))),
        Case(() => Sql.Select(Sql.Cardinality(Integers, Sql.ArrayCat(Integers, Numbers, RuntimeArray)))),
        Case(() => Sql.Select(Sql.Cardinality(Integers, Sql.ArrayConcat(Integers, RuntimeArray, RuntimeArray)))),
        Case(() => Sql.Select(Sql.Cardinality(Integers, Sql.ArrayConcat(Integers, RuntimeArray, Numbers)))),
        Case(() => Sql.Select(Sql.Cardinality(Integers, Sql.ArrayConcat(Integers, Numbers, RuntimeArray)))),
        Case(() => Sql.Select(Sql.One()).Where(Sql.ArrayContains(Integers, RuntimeArray, RuntimeElement))),
        Case(() => Sql.Select(Sql.One()).Where(Sql.ArrayContains(Integers, RuntimeArray, Sql.One()))),
        Case(() => Sql.Select(Sql.One()).Where(Sql.ArrayContains(Integers, Numbers, RuntimeElement))),
        Case(() => Sql.Select(Sql.Cardinality(Integers, Sql.ArrayFill(Integers, RuntimeElement, Sql.Array(Integers, Sql.One()), Sql.Array(Integers, Sql.One()))))),
        Case(() => Sql.Select(Sql.Cardinality(Integers, Sql.ArrayFilter(Integers, RuntimeArray, Sql.Lambda("v", SqlTypes.Int32, v => v.Eq(Sql.One())))))),
        Case(() => Sql.Select(Sql.Cardinality(Integers, Sql.ArrayFilter(Integers, RuntimeArray, v => v.Eq(Sql.One()))))),
        Case(() => Sql.Select(Sql.ArrayGet(Integers, Numbers, RuntimeElement, SqlTypes.NullableInt32))),
        Case(() => Sql.Select(Sql.ArrayLength(Integers, RuntimeArray))),
        Case(() => Sql.Select(Sql.Cardinality(Integers, Sql.ArrayMap(Integers, RuntimeArray, Integers, Sql.Lambda("v", SqlTypes.Int32, v => v))))),
        Case(() => Sql.Select(Sql.Cardinality(Integers, Sql.ArrayMap(Integers, RuntimeArray, Integers, v => v)))),
        Case(() => Sql.Select(Sql.One()).Where(Sql.ArrayNoneMatch(Integers, RuntimeArray, Sql.Lambda("v", SqlTypes.Int32, v => v.Eq(Sql.One()))))),
        Case(() => Sql.Select(Sql.One()).Where(Sql.ArrayNoneMatch(Integers, RuntimeArray, v => v.Eq(Sql.One())))),
        Case(() => Sql.Select(Sql.One()).Where(Sql.ArrayOverlap(Integers, RuntimeArray, RuntimeArray))),
        Case(() => Sql.Select(Sql.One()).Where(Sql.ArrayOverlap(Integers, RuntimeArray, Numbers))),
        Case(() => Sql.Select(Sql.One()).Where(Sql.ArrayOverlap(Integers, Numbers, RuntimeArray))),
        Case(() => Sql.Select(Sql.Cardinality(Integers, Sql.ArrayPrepend(Integers, RuntimeElement, RuntimeArray)))),
        Case(() => Sql.Select(Sql.Cardinality(Integers, Sql.ArrayPrepend(Integers, RuntimeElement, Numbers)))),
        Case(() => Sql.Select(Sql.Cardinality(Integers, Sql.ArrayPrepend(Integers, Sql.One(), RuntimeArray)))),
        Case(() => Sql.Select(Sql.Cardinality(Integers, Sql.ArrayRemove(Integers, RuntimeArray, RuntimeElement)))),
        Case(() => Sql.Select(Sql.Cardinality(Integers, Sql.ArrayRemove(Integers, RuntimeArray, Sql.One())))),
        Case(() => Sql.Select(Sql.Cardinality(Integers, Sql.ArrayRemove(Integers, Numbers, RuntimeElement)))),
        Case(() => Sql.Select(Sql.Cardinality(Integers, Sql.ArrayReplace(Integers, RuntimeArray, RuntimeElement, RuntimeElement)))),
        Case(() => Sql.Select(Sql.Cardinality(Integers, Sql.ArrayReplace(Integers, RuntimeArray, RuntimeElement, Sql.One())))),
        Case(() => Sql.Select(Sql.Cardinality(Integers, Sql.ArrayReplace(Integers, RuntimeArray, Sql.One(), RuntimeElement)))),
        Case(() => Sql.Select(Sql.Cardinality(Integers, Sql.ArrayReplace(Integers, RuntimeArray, Sql.One(), Sql.One())))),
        Case(() => Sql.Select(Sql.Cardinality(Integers, Sql.ArrayReplace(Integers, Numbers, RuntimeElement, RuntimeElement)))),
        Case(() => Sql.Select(Sql.Cardinality(Integers, Sql.ArrayReplace(Integers, Numbers, RuntimeElement, Sql.One())))),
        Case(() => Sql.Select(Sql.Cardinality(Integers, Sql.ArrayReplace(Integers, Numbers, Sql.One(), RuntimeElement)))),
        Case(() => Sql.Select(Sql.Cardinality(Integers, Sql.ArrayReverse(Integers, RuntimeArray)))),
        Case(() => Sql.Select(Sql.ArrayToString(Integers, RuntimeArray, Sql.Literal("marker")))),
        Case(() => Sql.Select(Sql.ArrayToString(Integers, RuntimeArray, RuntimeText))),
        Case(() => Sql.Select(Sql.ArrayToString(Integers, RuntimeArray, RuntimeText, RuntimeText))),
        Case(() => Sql.Select(Sql.ArrayToString(Integers, Numbers, RuntimeText))),
        Case(() => Sql.Select(Sql.Cardinality(Integers, RuntimeArray))),
        Case(() => Sql.Select(Sql.Cardinality(Strings, Sql.StringToArray(Strings, RuntimeText, Sql.Literal("marker"), Sql.Literal("marker"))))),
        Case(() => Sql.Select(Sql.Cardinality(Strings, Sql.StringToArray(Strings, RuntimeText, RuntimeText)))),
        Case(() => Sql.Select(Sql.Cardinality(Strings, Sql.StringToArray(Strings, RuntimeText, RuntimeText, RuntimeText)))),
    ];
}
