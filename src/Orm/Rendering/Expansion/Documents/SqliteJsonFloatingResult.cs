namespace Korda.Orm;

internal static class SqliteJsonFloatingResult
{
    // Each of these path methods produces a JSON number or signals an outcome.
    // A string such as "NaN" cannot become an SQL floating result through it.
    internal static bool EndsInNumber(IReadOnlyList<SqliteJsonSequenceWriter.Step> steps) =>
        steps is [.., { Kind: 's' or 'a' or 'f' or 'c' or 'i' or 'l' }];

    internal static bool Proves(SqlNode document, IReadOnlyList<SqliteJsonSequenceWriter.Step> steps)
    {
        // An empty array has no numeric input to convert. A strict subscript
        // signals ON ERROR and an ordinary subscript follows ON EMPTY.
        if (document is JsonConstructionNode { Operation: FunctionId.JsonArray, Returning: null, Arguments.IsEmpty: true } &&
            steps is [{ Kind: '[' or '*' }]) return true;
        var item = SqliteJsonFixedInput.Select(document, steps);
        if (item is null) return false;
        if (SqlSemanticBuilder.RelationalFieldType(item)?.Id.Value is "int16" or "int32" or "int64")
            return true;
        return item is LiteralNode { Value: TypedLiteral.DoubleValue number } && ExactJsonNumber(number.Value);
    }

    private static bool ExactJsonNumber(double value)
    {
        // JSON1 guarantees fifteen significant decimal digits for a floating SQL input.
        // If n / 2^k is exact and n * 5^k fits those digits, both the constructor and
        // the SQL REAL reader preserve the original value. The division operands fit
        // exactly in binary64. Other decimal strings can differ by one ULP on SQLite.
        double numerator = Math.Abs(value);
        for (long powerOfFive = 1, k = 0; k <= 15; k++, powerOfFive *= 5, numerator *= 2)
            if (double.IsInteger(numerator)) return numerator <= 999_999_999_999_999L / powerOfFive;
        return false;
    }
}
