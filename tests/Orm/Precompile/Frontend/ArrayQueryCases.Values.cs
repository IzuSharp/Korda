using System.Collections.Immutable;
using Korda.Orm;
using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis.CSharp;

internal static partial class ArrayQueryCases
{
    internal static void VerifyArrayValues(CSharpCompilation basis, ImmutableArray<ProfileCandidate> profiles)
    {
        int? delta = 2;
        VerifyCases(basis, profiles, [Case(() => Sql.Select(Sql.ArrayMap(Sql.ArrayType(SqlTypes.NullableInt32),
            Sql.Array(Sql.ArrayType(SqlTypes.NullableInt32), Sql.Literal((int?)1), Sql.Literal((int?)2),
                Sql.Literal((int?)null, SqlTypes.NullableInt32)), Sql.ArrayType(SqlTypes.NullableInt64),
            Sql.Lambda("item", SqlTypes.NullableInt32, item => item.Add(Sql.Value(delta, SqlTypes.NullableInt32))))))],
            [], "NullableArrayLambda", ", int? delta");
        VerifyCases(basis, profiles,
            [Case(() => Sql.Select(Sql.Cardinality(Integers, Integers.Value(RuntimeArray))))],
            ["array.captured-value"], "WholeArrayCapture", ", SqlArray<int> RuntimeArray");

        int first = 7, second = -3;
        VerifyCases(basis, profiles,
            [Case(() => Sql.Select(Sql.ArrayGet(Integers, Sql.Array(Integers, Sql.Value(first)), Sql.One(), SqlTypes.NullableInt32))),
             Case(() => Sql.Select(Sql.ArrayGet(Integers, Sql.Array(Integers,
                 (IEnumerable<Field<int>>)[Sql.Value(first), Sql.Value(second)]), Sql.Two(), SqlTypes.NullableInt32)))],
            [], "FixedArrayElementCaptures", ", int first, int second");

        var array = Sql.ArrayType(SqlTypes.Int32);
        var slot = Sql.Param("items", array.Type);
        const string body = "SqlRenderer.Render(Sql.Select(Sql.Cardinality(Integers, Integers.Value(items))), PostgreSqlProfile.Create()).Bind(values(items))";
        var declared = new ArrayCase(Expand(body), profile =>
        {
            var rendered = SqlRenderer.Render(Sql.Select(Sql.Cardinality(array, array.Value(slot))), PostgreSqlProfile.Create());
            return new(rendered.Id, rendered.Sql, rendered.Result, rendered.Parameters);
        });
        VerifyCases(basis, [.. profiles.Where(p => p.Profile.Family == PostgreSqlProfile.Create().Family)],
            [declared], ["array.parameter"], "WholeArrayHandle",
            ", System.Func<Param<SqlArray<int>>,ParameterValues> values", declarations: "var items = Sql.Param(\"items\", Sql.ArrayType(SqlTypes.Int32).Type);");
    }
}
