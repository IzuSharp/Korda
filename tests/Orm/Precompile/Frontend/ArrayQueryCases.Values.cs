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

        VerifyCases(basis, profiles,
            [Case(() => Sql.Select(Sql.Field(Arrays.Contains(Sql.Array(Sql.ArrayType(SqlTypes.NullableInt32),
                Sql.Literal((int?)1), Sql.Literal((int?)null, SqlTypes.NullableInt32)), Sql.Literal((int?)3))))),
             Case(() => Sql.Select(Sql.Field(Sql.ArrayContains(Sql.ArrayType(SqlTypes.NullableInt32),
                Sql.Array(Sql.ArrayType(SqlTypes.NullableInt32), Sql.Literal((int?)1), Sql.Literal((int?)null, SqlTypes.NullableInt32)),
                Sql.Literal((int?)3)))))],
            [], "ScalarMembershipAndContainment");

        int position = 1;
        var table = Table.Define(Sql.Name("adv_array"));
        VerifyCases(basis, profiles,
            [Case(() => Sql.Select(Arrays.Element(table.Column("v", Sql.ArrayType(SqlTypes.NullableInt32).Type), position)).From(table)),
             Case(() => Sql.Select(Arrays.Element(table.Column("v", Sql.ArrayType(SqlTypes.Int32).Type), position, SqlTypes.NullableInt32)).From(table)),
             Case(() => Sql.Select(Arrays.Element(table.Column("s", Sql.ArrayType(SqlTypes.Text).Type), position)).From(table)),
             Case(() => Sql.Select(Arrays.Element<string>(table.Column("s", Sql.ArrayType(SqlTypes.Text).Type), position, SqlTypes.Text)).From(table)),
             Case(() => Sql.Select(Arrays.Element(table.Column("v", SqlTypes.Nullable(Sql.ArrayType(SqlTypes.Int32).Type)), position)).From(table)),
             Case(() => Sql.Select(Sql.Field(Arrays.Contains<int>(table.Column("v", SqlTypes.Nullable(Sql.ArrayType(SqlTypes.NullableInt32).Type)),
                 Sql.Literal(3)))).From(table))],
            [], "OneBasedSequencePosition", ", int position", declarations: "var table = Table.Define(Sql.Name(\"adv_array\"));");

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
