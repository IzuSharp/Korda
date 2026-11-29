using System.Globalization;
using System.Text.Json;

namespace Korda.Orm.Conformance;

internal sealed class OracleMismatch(string dimension) : Exception($"Oracle mismatch in {dimension}.")
{
    internal string Dimension { get; } = dimension;
}

internal static class Comparison
{
    internal static void Sql(string expected, string actual, string profile, ParameterSpec[] expectedLayout,
        ParameterSpec[] actualLayout)
    {
        if (!SqlTokens.Read(expected, profile, expectedLayout).SequenceEqual(SqlTokens.Read(actual, profile, actualLayout)))
            throw new OracleMismatch("SQL");
    }

    internal static void Layout(ParameterSpec[] expected, ParameterSpec[] actual)
    {
        if (!expected.SequenceEqual(actual)) throw new OracleMismatch("parameters");
    }

    internal static void Result(ColumnSpec[] expected, ColumnSpec[] actual)
    {
        if (expected.Length != actual.Length) throw new OracleMismatch("result");
        for (int i = 0; i < expected.Length; i++)
        {
            var left = expected[i];
            var right = actual[i];
            if (left.Ordinal != right.Ordinal || left.Alias != right.Alias || left.SqlType != right.SqlType ||
                left.Nullable != right.Nullable || left.CollectionOrder != right.CollectionOrder || (left.Nested is null) != (right.Nested is null))
                throw new OracleMismatch("result");
            if (left.Nested is not null) Result(left.Nested, right.Nested!);
        }
    }

    internal static void Diagnostic(JsonElement expected, string? category, string? driverCode)
    {
        bool equal = expected.ValueKind switch
        {
            JsonValueKind.Null => category is null && driverCode is null,
            JsonValueKind.String => expected.GetString() == category && driverCode is null,
            JsonValueKind.Object => IsDatabaseDiagnostic(expected, category, driverCode),
            _ => false
        };
        if (!equal) throw new OracleMismatch("diagnostic");
    }

    private static bool IsDatabaseDiagnostic(JsonElement expectation, string? category, string? driverCode)
    {
        var value = expectation.Deserialize(CaseJsonContext.Default.DatabaseError)!;
        return value.Category == category && value.DriverCodes.Contains(driverCode, StringComparer.Ordinal);
    }

    internal static void Rows(OracleValue[][] expected, OracleValue[][] actual, RowComparison? comparison,
        double? tolerance = null, ColumnSpec[]? columns = null)
    {
        if (expected.Length != actual.Length) throw new OracleMismatch("rows");
        switch (comparison?.Mode ?? "bag")
        {
            case "ordered":
                for (int i = 0; i < expected.Length; i++)
                    if (!RowEqual(expected[i], actual[i], tolerance, columns)) throw new OracleMismatch("rows");
                break;
            case "bag":
                CompareBag(expected, actual, (left, right) => RowEqual(left, right, tolerance, columns));
                break;
            case "grouped":
                int from = 0;
                while (from < expected.Length)
                {
                    var keys = comparison!.KeyOrdinals;
                    int end = from + 1;
                    while (end < expected.Length && SameGroup(expected[from], expected[end], keys)) end++;
                    for (int i = from; i < end; i++)
                        if (!SameGroup(expected[from], actual[i], keys)) throw new OracleMismatch("rows");
                    CompareBag(expected[from..end], actual[from..end], (left, right) => RowEqual(left, right, tolerance, columns));
                    from = end;
                }
                break;
            default: throw new InvalidDataException("Unknown row comparison mode.");
        }
    }

    internal static bool SameGroup(OracleValue[] left, OracleValue[] right, int[] keys) =>
        keys.All(k => k >= 0 && k < left.Length && k < right.Length && Equal(left[k], right[k], null));

    private static bool RowEqual(OracleValue[] left, OracleValue[] right, double? tolerance, ColumnSpec[]? columns = null)
    {
        if (left.Length != right.Length) return false;
        for (int i = 0; i < left.Length; i++)
            if (!Equal(left[i], right[i], tolerance, columns?[i])) return false;
        return true;
    }

    private static void CompareBag<T>(T[] expected, T[] actual, Func<T, T, bool> equal)
    {
        // Matching preserves multiplicity, including when a float lies within tolerance of two rows.
        int[] matches = Enumerable.Repeat(-1, actual.Length).ToArray();
        bool Match(int left, bool[] seen)
        {
            for (int right = 0; right < actual.Length; right++)
            {
                if (seen[right] || !equal(expected[left], actual[right])) continue;
                seen[right] = true;
                if (matches[right] < 0 || Match(matches[right], seen))
                {
                    matches[right] = left;
                    return true;
                }
            }
            return false;
        }
        for (int i = 0; i < expected.Length; i++)
            if (!Match(i, new bool[actual.Length])) throw new OracleMismatch("rows");
    }

    private static bool Equal(OracleValue left, OracleValue right, double? tolerance, ColumnSpec? column = null) => (left, right) switch
    {
        (NullValue, NullValue) => true,
        (BooleanValue a, BooleanValue b) => a.Value == b.Value,
        (IntegerValue a, IntegerValue b) => long.Parse(a.Value, CultureInfo.InvariantCulture) ==
                                            long.Parse(b.Value, CultureInfo.InvariantCulture),
        (DecimalValue a, DecimalValue b) => ExactDecimal(a.Value) == ExactDecimal(b.Value),
        (DoubleValue a, DoubleValue b) => SameDouble(a.Value, b.Value, tolerance),
        (TextValue a, TextValue b) => a.Value == b.Value,
        (BytesValue a, BytesValue b) => string.Equals(a.Value, b.Value, StringComparison.OrdinalIgnoreCase),
        (ArrayValue a, ArrayValue b) => ArrayEqual(a.Value, b.Value, tolerance, column),
        (RowValue a, RowValue b) => RowEqual(a.Value, b.Value, tolerance, column?.Nested),
        _ => false
    };

    private static bool ArrayEqual(OracleValue[] left, OracleValue[] right, double? tolerance, ColumnSpec? column)
    {
        if (left.Length != right.Length) return false;
        var element = column is null ? null : column with { CollectionOrder = null };
        if (column?.CollectionOrder == "bag")
        {
            try { CompareBag(left, right, (a, b) => Equal(a, b, tolerance, element)); }
            catch (OracleMismatch) { return false; }
            return true;
        }
        return left.Zip(right).All(pair => Equal(pair.First, pair.Second, tolerance, element));
    }

    internal static void ValidateValue(OracleValue value)
    {
        switch (value)
        {
            case IntegerValue integer:
                if (!long.TryParse(integer.Value, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out _))
                    throw new InvalidDataException("An int64 oracle cell is out of range.");
                break;
            case DoubleValue number: _ = FloatBits(number.Value); break;
            case RowValue row: foreach (var item in row.Value) ValidateValue(item); break;
            case ArrayValue array: foreach (var item in array.Value) ValidateValue(item); break;
        }
    }

    private static string ExactDecimal(string value)
    {
        // No scale or precision loss even when the value exceeds System.Decimal.
        var canonical = value.Contains('.') ? value.TrimEnd('0').TrimEnd('.') : value;
        return canonical == "-0" ? "0" : canonical;
    }

    private static ulong FloatBits(string value) =>
        ulong.Parse(value.AsSpan(value.StartsWith("0x", StringComparison.OrdinalIgnoreCase) ? 2 : 0),
            NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture);

    private static bool SameDouble(string left, string right, double? tolerance)
    {
        ulong a = FloatBits(left), b = FloatBits(right);
        if (a == b) return true;
        if (tolerance is null) return false;
        double x = BitConverter.UInt64BitsToDouble(a), y = BitConverter.UInt64BitsToDouble(b);
        return double.IsFinite(x) && double.IsFinite(y) && Math.Abs(x - y) <= tolerance.Value;
    }
}
