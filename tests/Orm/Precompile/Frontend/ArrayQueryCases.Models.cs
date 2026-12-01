using Korda.Orm;

internal static partial class ArrayQueryCases
{
    private static IEnumerable<ArrayCase> ModelCases() =>
    [
        Case(() => Sql.Select(Sql.Literal(Numbers.GetArrayElements().Length))),
        Case(() => Sql.Array(Integers, Sql.Select(Sql.Two())).GetArrayQuery(SqlTypes.Int32)),
        Case(() => Sql.Select(Sql.Cardinality(Integers, Sql.ArrayAppend(Integers, Numbers, Sql.Zero())
            .WithArrayAppendArray(Sql.Array(Integers, Sql.Two())).GetArrayAppendArray().AsField(Integers.Type)))),
        Case(() => Sql.Select(Sql.ArrayAppend(Integers, Numbers, Sql.Zero())
            .WithArrayAppendAppend(Sql.Two()).GetArrayAppendAppend().AsField(SqlTypes.Int32))),
        Case(() => Sql.Select(Sql.ArrayPrepend(Integers, Sql.Zero(), Numbers)
            .WithArrayPrependPrepend(Sql.Two()).GetArrayPrependPrepend().AsField(SqlTypes.Int32))),
        Case(() => Sql.Select(Sql.Cardinality(Integers, Sql.ArrayPrepend(Integers, Sql.Zero(), Numbers)
            .WithArrayPrependArray(Sql.Array(Integers, Sql.Two())).GetArrayPrependArray().AsField(Integers.Type)))),
        Case(() => Sql.Select(Sql.Cardinality(Integers, Sql.ArrayConcat(Integers, Numbers, Sql.Array(Integers))
            .WithArrayConcatArray1(Sql.Array(Integers, Sql.Two())).GetArrayConcatArray1().AsField(Integers.Type)))),
        Case(() => Sql.Select(Sql.Cardinality(Integers, Sql.ArrayConcat(Integers, Numbers, Sql.Array(Integers))
            .WithArrayConcatArray2(Sql.Array(Integers, Sql.Two())).GetArrayConcatArray2().AsField(Integers.Type)))),
        Case(() => Sql.Select(Sql.Cardinality(Integers, Sql.ArrayContains(Integers, Numbers, Sql.Zero())
            .WithArrayContainsArray(Sql.Array(Integers, Sql.Two())).GetArrayContainsArray().AsField(Integers.Type)))),
        Case(() => Sql.Select(Sql.ArrayContains(Integers, Numbers, Sql.Zero())
            .WithArrayContainsValue(Sql.Two()).GetArrayContainsValue().AsField(SqlTypes.Int32))),
        Case(() => Sql.Select(Sql.Cardinality(Integers, Sql.ArrayGet(Integers, Numbers, Sql.One(), SqlTypes.NullableInt32)
            .WithArrayGetArray(Sql.Array(Integers, Sql.Two())).GetArrayGetArray().AsField(Integers.Type)))),
        Case(() => Sql.Select(Sql.ArrayGet(Integers, Numbers, Sql.One(), SqlTypes.NullableInt32)
            .WithArrayGetIndex(Sql.Two()).GetArrayGetIndex().AsField(SqlTypes.Int32))),
        Case(() => Sql.Select(Sql.Cardinality(Integers, Sql.ArrayOverlap(Integers, Numbers, Sql.Array(Integers))
            .WithArrayOverlapArray1(Sql.Array(Integers, Sql.Two())).GetArrayOverlapArray1().AsField(Integers.Type)))),
        Case(() => Sql.Select(Sql.Cardinality(Integers, Sql.ArrayOverlap(Integers, Numbers, Sql.Array(Integers))
            .WithArrayOverlapArray2(Sql.Array(Integers, Sql.Two())).GetArrayOverlapArray2().AsField(Integers.Type)))),
        Case(() => Sql.Select(Sql.Cardinality(Integers, Sql.ArrayReplace(Integers, Numbers, Sql.One(), Sql.Zero())
            .WithArrayReplaceArray(Sql.Array(Integers, Sql.Two())).GetArrayReplaceArray().AsField(Integers.Type)))),
        Case(() => Sql.Select(Sql.ArrayReplace(Integers, Numbers, Sql.One(), Sql.Zero())
            .WithArrayReplaceSearch(Sql.Two()).GetArrayReplaceSearch().AsField(SqlTypes.Int32))),
        Case(() => Sql.Select(Sql.ArrayReplace(Integers, Numbers, Sql.One(), Sql.Zero())
            .WithArrayReplaceReplace(Sql.Two()).GetArrayReplaceReplace().AsField(SqlTypes.Int32))),
        Case(() => Sql.Select(Sql.Cardinality(Integers, Sql.ArrayRemove(Integers, Numbers, Sql.Zero())
            .WithArrayRemoveArray(Sql.Array(Integers, Sql.Two())).GetArrayRemoveArray().AsField(Integers.Type)))),
        Case(() => Sql.Select(Sql.ArrayRemove(Integers, Numbers, Sql.Zero())
            .WithArrayRemoveRemove(Sql.Two()).GetArrayRemoveRemove().AsField(SqlTypes.Int32))),
        Case(() => Sql.Select(Sql.Cardinality(Integers, Sql.ArrayReverse(Integers, Numbers)
            .WithArrayReverseArray(Sql.Array(Integers, Sql.Two())).GetArrayReverseArray().AsField(Integers.Type)))),
        Case(() => Sql.Select(Sql.Cardinality(Integers, Sql.Cardinality(Integers, Numbers)
            .WithCardinalityArray(Sql.Array(Integers, Sql.Two())).GetCardinalityArray().AsField(Integers.Type)))),
        Case(() => Sql.Select(Sql.Cardinality(Integers, Sql.ArrayToString(Integers, Numbers, Sql.Literal(","))
            .WithArrayToStringArray(Sql.Array(Integers, Sql.Two())).GetArrayToStringArray().AsField(Integers.Type)))),
        Case(() => Sql.Select(Sql.ArrayToString(Integers, Numbers, Sql.Literal(","))
            .WithArrayToStringDelimiter(Sql.Literal("|")).GetArrayToStringDelimiter().AsField(SqlTypes.Text))),
        Case(() => Sql.Select(Sql.ArrayToString(Integers, Numbers, Sql.Literal(","))
            .WithArrayToStringNullString(Sql.Literal("_")).GetArrayToStringNullString()!.AsField(SqlTypes.Text))),
        Case(() => Sql.Select(Words
            .WithStringToArrayString(Sql.Literal("|")).GetStringToArrayString().AsField(SqlTypes.Text))),
        Case(() => Sql.Select(Words
            .WithStringToArrayDelimiter(Sql.Literal("|")).GetStringToArrayDelimiter().AsField(SqlTypes.Text))),
        Case(() => Sql.Select(Words
            .WithStringToArrayNullString(Sql.Literal("_")).GetStringToArrayNullString()!.AsField(SqlTypes.Text))),
        Case(() => Sql.Select(Sql.Literal(Sql.ArrayToString(Integers, Numbers, Sql.Literal(","), Sql.Literal("_"))
            .WithArrayToStringNullString<string?, string>(null).GetArrayToStringNullString() is null))),
        Case(() => Sql.Select(Sql.Literal(Words.WithStringToArrayNullString<SqlArray<string?>, string>(null).GetStringToArrayNullString() is null))),
        Case(() => Sql.Select(Sql.ArrayGet(Integers, Sql.ArrayReplace(Integers, Numbers, Sql.One(), Sql.Two())
            .WithArrayReplaceArray(Sql.Array(Integers, Sql.Zero(), Sql.Literal(7)))
            .WithArrayReplaceSearch(Sql.Zero()).WithArrayReplaceReplace(Sql.Literal(9)), Sql.One(), SqlTypes.NullableInt32))),
        Case(() => Sql.Select(Sql.One()).Where(Sql.ArrayContains(Integers, Numbers, Sql.Zero()).WithArrayContainsValue(Sql.Two())))
    ];
}
