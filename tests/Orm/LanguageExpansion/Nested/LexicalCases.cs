using System.Globalization;
using Korda.Orm;

internal static class LexicalCases
{
    internal static void Run(string vectors)
    {
        var geo = SqlGeometry.ValueOf("SRID=4326;POINT(1 2)");
        var geography = SqlGeography.ValueOf(geo.Data);
        if (geo.Equals(geography) || !geo.Equals(SqlGeometry.ValueOf(geo.Data)) || SqlGeography.OrNull(null) != null ||
            SqlGeometry.ValueOf(null).Data != "null" || SqlGeography.ValueOf("").Data != "") throw new Exception("Separate spatial lexical carriers");
        if (SqlDecfloat.OrNull(null) != null || SqlDecfloat.ValueOf(null).Data != "null" ||
            !SqlDecfloat.ValueOf("00120.000").Equals(SqlDecfloat.ValueOf("1.2e2")) ||
            SqlDecfloat.ValueOf("0.0").Equals(SqlDecfloat.ValueOf("0")) ||
            !SqlDecfloat.ValueOf("nAn").Equals(SqlDecfloat.ValueOf("-NAN"))) throw new Exception("Decimal floating identity");
        foreach (var line in File.ReadLines(vectors))
        {
            var cells = line.Split('\t');
            var value = SqlDecfloat.ValueOf(cells[0]);
            var actual = new List<string> { value.Data, value.ToString(), value.IsNaN.ToString().ToLowerInvariant(),
                value.IsPositiveInfinity.ToString().ToLowerInvariant(), value.IsNegativeInfinity.ToString().ToLowerInvariant() };
            try
            {
                actual.Add(BitConverter.SingleToUInt32Bits(value.FloatValue()).ToString("x8", CultureInfo.InvariantCulture));
                actual.Add(BitConverter.DoubleToUInt64Bits(value.DoubleValue()).ToString("x16", CultureInfo.InvariantCulture));
                actual.Add(value.IntValue().ToString(CultureInfo.InvariantCulture));
                actual.Add(value.LongValue().ToString(CultureInfo.InvariantCulture));
            }
            catch (FormatException) { actual.AddRange(["invalid","invalid","invalid","invalid"]); }
            if (!actual.SequenceEqual(cells)) throw new Exception("Decfloat " + cells[0] + " expected " + line + " actual " + string.Join('\t',actual));
        }
    }
}
