using System.Text.Json;

namespace Korda.Orm.ScalarTests;

internal static partial class Program
{
    private static void WriteSqliteMathCases(string file)
    {
        using var stream = File.Create(file);
        using var json = new Utf8JsonWriter(stream);
        json.WriteStartArray();
        Add("acos", Sql.Acos(1D), 0); Add("acosh", Sql.Acosh(1D), 0);
        Add("asin", Sql.Asin(0D), 0); Add("asinh", Sql.Asinh(0D), 0);
        Add("atan", Sql.Atan(1D), Math.PI/4); Add("atanh", Sql.Atanh(0D), 0);
        Add("atan2", Sql.Atan2(-1D,0D), -Math.PI/2);
        Add("cos", Sql.Cos(0D), 1); Add("cosh", Sql.Cosh(0D), 1);
        Add("sin", Sql.Sin(0D), 0); Add("sinh", Sql.Sinh(0D), 0);
        Add("tan", Sql.Tan(0D), 0); Add("tanh", Sql.Tanh(0D), 0);
        Add("exp", Sql.Exp(0D), 1); Add("ln", Sql.Ln(Math.E), 1); Add("log10", Sql.Log10(100D), 2);
        Add("log", Sql.Log(8D,2), 3); Add("power", Sql.Power(2D,5D), 32);
        Add("sqrt", Sql.Sqrt(9D), 3); Add("root", Sql.Root(81D,4D), 3); Add("cbrt", Sql.Cbrt(8D), 2);
        Add("cot", Sql.Cot(Math.PI/4), 1); Add("coth", Sql.Coth(1D), 1/Math.Tanh(1));
        Add("acot", Sql.Acot(0D), Math.PI/2); Add("acoth", Sql.Acoth(2D), Math.Atanh(0.5));
        Add("sqrt-domain", Sql.Sqrt(-1D), null); Add("atanh-domain", Sql.Atanh(2D), null);
        Add("null", Sql.SinNullable((double?)null), null);
        json.WriteEndArray();

        void Add<T>(string id, Field<T> field, double? expected)
        {
            var w = new Writer(DatabaseFamily.Sqlite, math: true);
            w.Visit(field.Node, 0);
            Expect("KORM-DIALECT-001", () => Render(field, DatabaseFamily.Sqlite));
            json.WriteStartObject();
            json.WriteString("case",id); json.WriteString("sql",w.Sql);
            if (expected.HasValue) json.WriteNumber("expected",expected.Value); else json.WriteNull("expected");
            json.WriteStartArray("arguments");
            var visitor = new Arguments(json);
            foreach (var occurrence in w.Parameters) field.Captured.Accept(occurrence, visitor);
            json.WriteEndArray(); json.WriteEndObject();
        }
    }
}
