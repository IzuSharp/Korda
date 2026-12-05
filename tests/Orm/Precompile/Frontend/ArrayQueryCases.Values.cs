using System.Collections.Immutable;
using Korda.Orm;
using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis.CSharp;

internal static partial class ArrayQueryCases
{
    internal static void VerifyArrayValues(CSharpCompilation basis, ImmutableArray<ProfileCandidate> profiles)
    {
        VerifyCases(basis, profiles,
            [Case(() => Sql.Select(Sql.Cardinality(Integers, Integers.Value(RuntimeArray))))],
            ["array.captured-value"], "WholeArrayCapture", ", SqlArray<int> RuntimeArray");

        VerifyCases(basis, profiles,
            [Case(() => Sql.Select(Sql.Field(Arrays.Contains(Sql.Array(Sql.ArrayType(SqlTypes.NullableInt32),
                Sql.Literal((int?)1), Sql.Literal((int?)null, SqlTypes.NullableInt32)), Sql.Literal((int?)3))))),
             Case(() => Sql.Select(Sql.Field(Sql.ArrayContains(Sql.ArrayType(SqlTypes.NullableInt32),
                Sql.Array(Sql.ArrayType(SqlTypes.NullableInt32), Sql.Literal((int?)1), Sql.Literal((int?)null, SqlTypes.NullableInt32)),
                Sql.Literal((int?)3)))))],
            [], "ScalarMembershipAndContainment");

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
