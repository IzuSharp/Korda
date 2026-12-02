using Korda.Orm;

internal static partial class ArrayQueryCases
{
    private static IEnumerable<ArrayCase> DecfloatQueries() =>
    [
        Case(() => Sql.Select(Sql.Literal(SqlDecfloat.ValueOf("0x1.0000000000001p+0").DoubleValue()))),
        Case(() => Sql.Select(Sql.Literal(SqlDecfloat.ValueOf("0x1.000002p+0").FloatValue()))),
        Case(() => Sql.Select(Sql.Literal(SqlDecfloat.ValueOf("-7.99").IntValue()))),
        Case(() => Sql.Select(Sql.Literal(SqlDecfloat.ValueOf("1e200").LongValue()))),
        Case(() => Sql.Select(Sql.Literal(SqlDecfloat.ValueOf("NaN").IntValue()))),
        Case(() => Sql.Select(Sql.Literal(SqlDecfloat.ValueOf("+NaN").IsNaN))),
        Case(() => Sql.Select(Sql.Literal(SqlDecfloat.ValueOf("-inf").IsNegativeInfinity))),
        Case(() => Sql.Select(Sql.Literal(SqlDecfloat.ValueOf("+Infinity").IsPositiveInfinity))),
        Case(() => Sql.Select(Sql.Literal(SqlDecfloat.ValueOf("not numeric").IsNaN)))
    ];
}
