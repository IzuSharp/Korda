using System.Collections.Immutable;
using Korda.Orm;
using Korda.Orm.Compilation;

[assembly: CompiledSchema("catalog", "hash", 0, 1, "{}")]
[assembly: SqlPrecompile(SqlPrecompilePolicy.Auto)]

namespace PublicConsumer;

[SqlPrecompile(SqlPrecompilePolicy.Require, ProfileNames = ["sqlite"])]
internal static class FrozenAndReplay
{
    [SqlPrecompile(SqlPrecompilePolicy.Off, Reason = "Explicit dynamic shape")]
    internal static void Consume<T>(Field<T> field, Param<T> parameter, ListParam<T> list, T value,
        Query<T> query, SqlType<T> type, SqlProfile profile, ResultShape result)
    {
        Condition equality = field.Eq(parameter);
        var values = ParameterValues.Build(builder =>
        {
            builder.Add(parameter, value);
            builder.AddList(list, new[] { value });
        });
        CapturedParameter<T> captured = values.GetCaptured(parameter);
        var occurrence = new ParameterOccurrence(parameter.Id, -1, 0, "p0", type.Descriptor)
        {
            Constraint = ParameterValueConstraint.None
        };
        ParameterCapture.Validate(in captured, occurrence);
        values.ValidateCapturedList(list, 1);
        var shape = new ListParameterShape(list.Id, type.Descriptor, 1);
        values.ValidateCapturedList(list, shape);
        CapturedParameter<T> element = values.GetCapturedElement(list, 1, 0);
        Field<T> replayed = CompiledSqlValues.FromCaptured(in captured);
        Condition contains = CompiledSqlValues.In(field, [element]);
        Condition excludes = CompiledSqlValues.NotIn(field, [element]);
        var count = ParameterCapture.NonNegativeInt32(SqlTypes.Int32, 1, "count");
        Query<T> limited = CompiledSqlReplay.Limit(query, in count);
        Query<T> offset = CompiledSqlReplay.Offset(query, in count);
        RenderedTemplate<T> template = SqlTemplates.FromCompiled<T>(new("query"), "select 1", profile,
            [occurrence], [shape], result, "0.4.0");
        RenderedMutationTemplate command = SqlTemplates.FromCompiledCommand(new("mutation"), "delete from t",
            profile, [occurrence], [shape], "0.4.0");
        ImmutableArray<ListParameterShape> queryLists = template.ListParameters;
        ImmutableArray<ListParameterShape> commandLists = command.ListParameters;
    }

    internal static Condition NullableSql(Field<long?> column)
        => column.Eq(Sql.Param("id", SqlTypes.NullableInt64));
}
