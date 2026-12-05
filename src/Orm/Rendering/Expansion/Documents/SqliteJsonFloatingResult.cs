namespace Korda.Orm;

internal static class SqliteJsonFloatingResult
{
    // A numeric item method and a positive type filter can only retain numbers.
    // Further filters may discard those items. A new selector or method can
    // change their type, so a proof before that operation no longer applies.
    internal static bool EndsInNumber(IReadOnlyList<SqliteJsonSequenceWriter.Step> steps)
    {
        for (int i = steps.Count - 1; i >= 0; i--)
        {
            var step = steps[i];
            if (step.Kind is 's' or 'a' or 'f' or 'c' or 'i' or 'l' || step is { Kind: '=', Path: "number" }) return true;
            if (!SqliteJsonFilter.IsFilter(step)) return false;
        }
        return false;
    }

    // CASE and COALESCE forward one already stored document without converting
    // any of its numbers to SQLite REAL. A JSON constructor can format a SQL
    // floating input first, so it cannot supply the same original number token.
    internal static bool StoredChoice(SqlNode node) => node switch
    {
        FunctionNode { Function: FunctionId.Coalesce, ConversionId: null, Distinct: false } choice =>
            choice.Arguments.Length >= 2 && choice.Arguments.All(StoredBranch),
        CaseNode { ConversionId: null } choice => !choice.Branches.IsEmpty &&
            choice.Branches.All(branch => StoredBranch(branch.Result)) && (choice.Else is null || StoredBranch(choice.Else)),
        _ => false
    };

    private static bool StoredBranch(SqlNode node)
    {
        var type = SqlSemanticBuilder.RelationalFieldType(node);
        return (type == Sql.JsonType.Descriptor || type == Sql.NullableJsonType.Descriptor) &&
            (node is LiteralNode or ParameterNode or ColumnNode or NamedFunctionNode || StoredChoice(node));
    }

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

    internal static bool IntegralConstructor(SqlNode document, IReadOnlyList<SqliteJsonSequenceWriter.Step> steps, bool variablePath)
    {
        // JSON1 serializes a signed INTEGER without converting to REAL. A
        // member/index may select an integer, JSON null or a container.
        if ((variablePath || steps.All(step => step.Kind is '.' or '[')) &&
            SqliteJsonFixedInput.EveryScalarLeaf(document, Integer)) return true;
        if (variablePath) return false;
        return SqliteJsonFixedInput.EveryBranch(document, branch =>
        {
            var item = SqliteJsonFixedInput.Select(branch, steps, allowScalarFilters: true, allowScalarChoices: true);
            return item is not null && SqliteJsonFixedInput.EveryBranch(item, Integer);
        });

        static bool Integer(SqlNode value) => value is LiteralNode or ParameterNode { ConversionId: null } &&
            SqlSemanticBuilder.RelationalFieldType(value) is { } type && SqliteJsonIntegerWriter.Bounds(type).HasValue;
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
