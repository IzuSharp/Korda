using Korda.Orm;
using Korda.Orm.Compilation;

namespace ExpressionConsumer;

// Compiled in an unrelated assembly, including the public generated-code replay methods.
public static class PublicCalls
{
    public static void Run()
    {
        var users = Table.Define(new SqlName(["users"]));
        var age = users.Column("age", SqlTypes.NullableInt32);
        var name = users.Column("name", SqlTypes.Text);
        var id = users.Column("id", SqlTypes.Int32);
        var limit = Sql.Param("limit", SqlTypes.Int32);
        var token = ParameterCapture.Capture(SqlTypes.Int32, 3);
        var frozen = CompiledSqlValues.FromCaptured(token);
        _ = CompiledSqlValues.NotIn(id, [token, token]).Or(CompiledSqlValues.In(id, []));
        _ = age.In(new int?[] { 1, null }).And(name.NotLike("x!_%", '!'));
        Field<long?> difference = age.Subtract(2);
        Field<long> promoted = id.Add(limit);
        Field<double> floating = Sql.Literal(2f, SqlTypes.Float32).Multiply(2f);
        _ = difference.Lt(promoted.Nullable());
        _ = floating.Divide(0d);
        _ = id.NotBetween(limit, frozen);
        _ = Sql.Case(name, SqlTypes.Int32).When("Ada", limit).When(name, 2).Else(id);
        _ = Sql.Case(SqlTypes.Text).When(id.Gt(3), name).EndReference();
        _ = Sql.Row(id, name).Eq(new Row<int, string>(1, "Ada"));
        _ = Sql.Row(id, id, id, id, id, id, id, id).IsNotNull();
        _ = Sql.CountDistinct(name);
        _ = Sql.Avg(age);
    }
}
